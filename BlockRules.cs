using System.Collections.Immutable;
using System.Net;

public sealed record DnsOverride(IPAddress Address, string Reason);

public sealed class BlockRules
{
    private readonly ImmutableHashSet<string> _adult;
    private readonly ImmutableHashSet<string> _ads;
    private readonly ImmutableHashSet<string> _doh;
    private readonly ImmutableDictionary<string, DnsOverride> _overrides;

    private BlockRules(
        ImmutableHashSet<string> adult,
        ImmutableHashSet<string> ads,
        ImmutableHashSet<string> doh,
        ImmutableDictionary<string, DnsOverride> overrides)
    {
        _adult = adult;
        _ads = ads;
        _doh = doh;
        _overrides = overrides;
    }

    public int AdultCount => _adult.Count;
    public int AdCount => _ads.Count;
    public int DohCount => _doh.Count;
    public int OverrideCount => _overrides.Count;

    public static BlockRules Load(string baseDirectory)
    {
        var blocklists = Path.Combine(baseDirectory, "blocklists");
        Directory.CreateDirectory(blocklists);

        return new BlockRules(
            LoadDomains(Path.Combine(blocklists, "adult-domains.txt")),
            LoadDomains(Path.Combine(blocklists, "ad-domains.txt")),
            LoadDomains(Path.Combine(blocklists, "doh-domains.txt")),
            LoadOverrides(Path.Combine(blocklists, "safe-search-overrides.txt")));
    }

    public bool ShouldBlock(string domain, out string reason)
    {
        var normalized = Normalize(domain);
        if (normalized.Length == 0)
        {
            reason = "invalid";
            return false;
        }

        if (Matches(_adult, normalized))
        {
            reason = "adult";
            return true;
        }

        if (Matches(_ads, normalized))
        {
            reason = "ad";
            return true;
        }

        if (Matches(_doh, normalized))
        {
            reason = "doh";
            return true;
        }

        reason = "none";
        return false;
    }

    public bool TryGetOverride(string domain, out DnsOverride dnsOverride)
    {
        return _overrides.TryGetValue(Normalize(domain), out dnsOverride!);
    }

    private static ImmutableHashSet<string> LoadDomains(string path)
    {
        if (!File.Exists(path))
        {
            return ImmutableHashSet<string>.Empty;
        }

        var builder = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(path))
        {
            var parsed = ParseDomainLine(line);
            if (parsed.Length > 0)
            {
                builder.Add(parsed);
            }
        }

        return builder.ToImmutable();
    }

    private static ImmutableDictionary<string, DnsOverride> LoadOverrides(string path)
    {
        if (!File.Exists(path))
        {
            return ImmutableDictionary<string, DnsOverride>.Empty;
        }

        var builder = ImmutableDictionary.CreateBuilder<string, DnsOverride>(StringComparer.Ordinal);
        foreach (var raw in File.ReadLines(path))
        {
            var line = StripComment(raw);
            if (line.Length == 0)
            {
                continue;
            }

            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && IPAddress.TryParse(parts[1], out var address))
            {
                var domain = Normalize(parts[0]);
                if (domain.Length > 0)
                {
                    builder[domain] = new DnsOverride(address, parts.Length >= 3 ? parts[2] : "override");
                }
            }
        }

        return builder.ToImmutable();
    }

    private static bool Matches(ImmutableHashSet<string> rules, string domain)
    {
        if (rules.Contains(domain))
        {
            return true;
        }

        foreach (var rule in rules)
        {
            if (domain.EndsWith("." + rule, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string ParseDomainLine(string raw)
    {
        var line = StripComment(raw);
        if (line.Length == 0)
        {
            return string.Empty;
        }

        var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && (parts[0] == "0.0.0.0" || parts[0] == "127.0.0.1" || parts[0] == "::1"))
        {
            return Normalize(parts[1]);
        }

        return Normalize(parts[0]);
    }

    private static string StripComment(string line)
    {
        var index = line.IndexOf('#');
        if (index >= 0)
        {
            line = line[..index];
        }

        return line.Trim();
    }

    private static string Normalize(string domain)
    {
        domain = domain.Trim().TrimEnd('.').ToLowerInvariant();
        domain = domain.TrimStart('*').TrimStart('.').TrimStart('|').TrimEnd('^');
        return domain.All(c => char.IsLetterOrDigit(c) || c is '-' or '.') ? domain : string.Empty;
    }
}

