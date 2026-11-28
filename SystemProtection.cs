using Microsoft.Win32;
using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Nodes;

public sealed class SystemProtection
{
    private const string RedirectExtensionId = "jdhglncmgdjddhnfedbdpppjegfnehal";
    private const string RedirectExtensionVersion = "1.2.5";

    private static readonly string[] ReelsPatterns =
    [
        "youtube.com/shorts",
        "youtube.com/shorts/*",
        "www.youtube.com/shorts",
        "www.youtube.com/shorts/*",
        "m.youtube.com/shorts",
        "m.youtube.com/shorts/*",
        "*://*.youtube.com/shorts",
        "*://*.youtube.com/shorts*",
        "*://youtube.com/shorts*",
        "*://youtube.com/shorts/*",
        "*://www.youtube.com/shorts*",
        "*://www.youtube.com/shorts/*",
        "*://m.youtube.com/shorts*",
        "*://m.youtube.com/shorts/*",
        "instagram.com/reel",
        "instagram.com/reel/*",
        "instagram.com/reels",
        "instagram.com/reels/*",
        "instagram.com/explore",
        "instagram.com/explore/*",
        "www.instagram.com/reel",
        "www.instagram.com/reel/*",
        "www.instagram.com/reels",
        "www.instagram.com/reels/*",
        "www.instagram.com/explore",
        "www.instagram.com/explore/*",
        "*://*.instagram.com/reel",
        "*://*.instagram.com/reel*",
        "*://*.instagram.com/reels",
        "*://*.instagram.com/reels*",
        "*://*.instagram.com/explore",
        "*://*.instagram.com/explore*",
        "tiktok.com/foryou",
        "tiktok.com/foryou*",
        "www.tiktok.com/foryou",
        "www.tiktok.com/foryou*",
        "tiktok.com/following",
        "tiktok.com/following*",
        "www.tiktok.com/following",
        "www.tiktok.com/following*",
        "tiktok.com/@*/video/*",
        "www.tiktok.com/@*/video/*",
        "*://*.tiktok.com/*/video/*",
        "*://*.tiktok.com/*/video*",
        "*://*.tiktok.com/foryou*",
        "*://*.tiktok.com/following*"
    ];

    private readonly string _stateDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "BlokatorDesktop");

    private string DnsBackupPath => Path.Combine(_stateDir, "dns-backup.json");
    private string ChromeMachineBackupPath => Path.Combine(_stateDir, "chrome-hklm-urlblocklist-backup.json");
    private string ChromeUserBackupPath => Path.Combine(_stateDir, "chrome-hkcu-urlblocklist-backup.json");
    private string EdgeMachineBackupPath => Path.Combine(_stateDir, "edge-hklm-urlblocklist-backup.json");
    private string EdgeUserBackupPath => Path.Combine(_stateDir, "edge-hkcu-urlblocklist-backup.json");
    private string DnsMarkerPath => Path.Combine(_stateDir, "dns-family-filter.enabled");
    private string ReelsMarkerPath => Path.Combine(_stateDir, "reels.enabled");
    private string BlackFilterMarkerPath => Path.Combine(_stateDir, "black-filter.enabled");
    private string AdBlockMarkerPath => Path.Combine(_stateDir, "ad-block.enabled");
    private string RedirectExtensionDir => Path.Combine(_stateDir, "chromium-redirect-extension");
    private string RedirectCrxPath => Path.Combine(RedirectExtensionDir, "reels-redirect.crx");
    private string RedirectUpdateXmlPath => Path.Combine(RedirectExtensionDir, "updates.xml");
    private string RedirectCrxSourcePath => Path.Combine(AppContext.BaseDirectory, "browser-extension", "dist", "chromium", "reels-redirect.crx");

    public bool IsDnsProtectionEnabled() => File.Exists(DnsMarkerPath);

    public bool IsReelsRedirectEnabled() =>
        File.Exists(ReelsMarkerPath) && IsChromiumGuardInstalled();

    public bool IsBlackFilterEnabled() => File.Exists(BlackFilterMarkerPath) && IsChromiumGuardInstalled();

    public bool IsAdBlockEnabled() => File.Exists(AdBlockMarkerPath) && IsChromiumGuardInstalled();

    public bool AreReelsPoliciesEnabled()
    {
        var enabled =
            HasChromiumPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome\URLBlocklist") ||
            HasChromiumPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Google\Chrome\URLBlocklist") ||
            HasChromiumPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist") ||
            HasChromiumPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist") ||
            File.Exists(ReelsMarkerPath) ||
            HasFirefoxPolicy();

        if (!enabled && File.Exists(ReelsMarkerPath))
        {
            try
            {
                File.Delete(ReelsMarkerPath);
            }
            catch
            {
            }
        }

        return enabled;
    }

    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public async Task SetDnsToFamilyFilterAsync()
    {
        Directory.CreateDirectory(_stateDir);
        var script = """
param([string]$StateDir, [string]$BackupPath, [string]$MarkerPath)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $StateDir | Out-Null

$providers = @(
    @{
        Name = "CleanBrowsing Family"
        IPv4 = @("185.228.168.168", "185.228.169.168")
        IPv6 = @("2a0d:2a00:1::", "2a0d:2a00:2::")
    },
    @{
        Name = "Cloudflare Family"
        IPv4 = @("1.1.1.3", "1.0.0.3")
        IPv6 = @("2606:4700:4700::1113", "2606:4700:4700::1003")
    }
)

$selected = $null
foreach ($provider in $providers) {
    try {
        Resolve-DnsName -Name "example.com" -Server $provider.IPv4[0] -ErrorAction Stop | Out-Null
        $selected = $provider
        break
    }
    catch {
    }
}

if ($null -eq $selected) {
    throw "Family DNS provideri nisu dostupni sa ove mreze. DNS nije promenjen."
}

if (-not (Test-Path $BackupPath)) {
    Get-DnsClientServerAddress |
        Where-Object { $_.AddressFamily -in @("IPv4", "IPv6") } |
        Select-Object InterfaceIndex, InterfaceAlias, AddressFamily, ServerAddresses |
        ConvertTo-Json -Depth 5 |
        Set-Content -Path $BackupPath -Encoding UTF8
}
$targets = Get-NetIPInterface |
    Where-Object { $_.ConnectionState -eq "Connected" -and $_.InterfaceAlias -notmatch "Loopback" }
foreach ($target in $targets) {
    if ($target.AddressFamily -eq "IPv4") {
        Set-DnsClientServerAddress -InterfaceIndex $target.InterfaceIndex -ServerAddresses $selected.IPv4
    }
    elseif ($target.AddressFamily -eq "IPv6") {
        Set-DnsClientServerAddress -InterfaceIndex $target.InterfaceIndex -ServerAddresses $selected.IPv6
    }
}
$selected.Name | Set-Content -Path $MarkerPath -Encoding UTF8
""";

        await RunPowerShellAsync(script, _stateDir, DnsBackupPath, DnsMarkerPath);
    }

    public async Task RestoreDnsAsync()
    {
        Directory.CreateDirectory(_stateDir);
        var script = """
param([string]$BackupPath, [string]$MarkerPath)
$ErrorActionPreference = "Stop"
if (Test-Path $BackupPath) {
    $items = @(Get-Content -Path $BackupPath -Raw | ConvertFrom-Json)
    foreach ($item in $items) {
        $addresses = @($item.ServerAddresses)
        if ($addresses.Count -gt 0) {
            Set-DnsClientServerAddress -InterfaceIndex $item.InterfaceIndex -ServerAddresses $addresses
        }
        else {
            Set-DnsClientServerAddress -InterfaceIndex $item.InterfaceIndex -ResetServerAddresses
        }
    }
}
else {
    Get-NetIPInterface |
        Where-Object { $_.ConnectionState -eq "Connected" -and $_.InterfaceAlias -notmatch "Loopback" } |
        ForEach-Object { Set-DnsClientServerAddress -InterfaceIndex $_.InterfaceIndex -ResetServerAddresses }
}
if (Test-Path $MarkerPath) {
    Remove-Item -LiteralPath $MarkerPath -Force
}
""";

        await RunPowerShellAsync(script, DnsBackupPath, DnsMarkerPath);
    }

    public void InstallReelsPolicies()
    {
        Directory.CreateDirectory(_stateDir);
        File.WriteAllText(ReelsMarkerPath, "1");
        PrepareChromiumRedirectExtension();
        InstallChromiumList(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome\URLBlocklist", ChromeMachineBackupPath);
        InstallChromiumList(Registry.CurrentUser, @"SOFTWARE\Policies\Google\Chrome\URLBlocklist", ChromeUserBackupPath);
        InstallChromiumList(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist", EdgeMachineBackupPath);
        InstallChromiumList(Registry.CurrentUser, @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist", EdgeUserBackupPath);
        InstallChromiumGuard();
        WriteChromiumGuardManagedPolicy();
        InstallFirefoxPolicies();
    }

    public void RemoveReelsPolicies()
    {
        RestoreChromiumList(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome\URLBlocklist", ChromeMachineBackupPath);
        RestoreChromiumList(Registry.CurrentUser, @"SOFTWARE\Policies\Google\Chrome\URLBlocklist", ChromeUserBackupPath);
        RestoreChromiumList(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist", EdgeMachineBackupPath);
        RestoreChromiumList(Registry.CurrentUser, @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist", EdgeUserBackupPath);
        RemoveFirefoxPolicies();
        if (File.Exists(ReelsMarkerPath))
        {
            File.Delete(ReelsMarkerPath);
        }

        WriteChromiumGuardManagedPolicy();
        RemoveChromiumGuardIfUnused();
    }

    public void InstallBlackFilterPolicies()
    {
        Directory.CreateDirectory(_stateDir);
        File.WriteAllText(BlackFilterMarkerPath, "1");
        PrepareChromiumRedirectExtension();
        InstallChromiumGuard();
        WriteChromiumGuardManagedPolicy();
    }

    public void RemoveBlackFilterPolicies()
    {
        if (File.Exists(BlackFilterMarkerPath))
        {
            File.Delete(BlackFilterMarkerPath);
        }

        WriteChromiumGuardManagedPolicy();
        RemoveChromiumGuardIfUnused();
    }

    public void InstallAdBlockPolicies()
    {
        Directory.CreateDirectory(_stateDir);
        File.WriteAllText(AdBlockMarkerPath, "1");
        PrepareChromiumRedirectExtension();
        InstallChromiumGuard();
        WriteChromiumGuardManagedPolicy();
    }

    public void RemoveAdBlockPolicies()
    {
        if (File.Exists(AdBlockMarkerPath))
        {
            File.Delete(AdBlockMarkerPath);
        }

        WriteChromiumGuardManagedPolicy();
        RemoveChromiumGuardIfUnused();
    }

    public async Task EmergencyRestoreAsync()
    {
        await RestoreDnsAsync();
        RemoveReelsPolicies();
        RemoveBlackFilterPolicies();
        RemoveAdBlockPolicies();
    }

    public string GetStatusSummary()
    {
        var chrome =
            HasChromiumPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome\URLBlocklist") ||
            HasChromiumPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Google\Chrome\URLBlocklist");
        var edge =
            HasChromiumPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist") ||
            HasChromiumPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Microsoft\Edge\URLBlocklist");
        var firefox = HasFirefoxPolicy();
        return $"Chrome policy: {(chrome ? "on" : "off")} | Edge policy: {(edge ? "on" : "off")} | Redirect: {(IsReelsRedirectEnabled() ? "on" : "off")} | Black filter: {(IsBlackFilterEnabled() ? "on" : "off")} | Ads: {(IsAdBlockEnabled() ? "on" : "off")} | Firefox policy: {(firefox ? "on" : "off")}";
    }

    private void PrepareChromiumRedirectExtension()
    {
        if (!File.Exists(RedirectCrxSourcePath))
        {
            throw new FileNotFoundException("Redirect extension package is missing.", RedirectCrxSourcePath);
        }

        Directory.CreateDirectory(RedirectExtensionDir);
        File.Copy(RedirectCrxSourcePath, RedirectCrxPath, overwrite: true);

        var crxUri = SecurityElement.Escape(new Uri(RedirectCrxPath).AbsoluteUri);
        var xml = $$"""
<?xml version="1.0" encoding="UTF-8"?>
<gupdate xmlns="http://www.google.com/update2/response" protocol="2.0">
  <app appid="{{RedirectExtensionId}}">
    <updatecheck codebase="{{crxUri}}" version="{{RedirectExtensionVersion}}" />
  </app>
</gupdate>
""";

        File.WriteAllText(RedirectUpdateXmlPath, xml);
    }

    private string RedirectInstallValue() => RedirectExtensionId + ";" + new Uri(RedirectUpdateXmlPath).AbsoluteUri;

    private bool IsChromiumGuardInstalled() =>
        HasChromiumRedirectPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist") ||
        HasChromiumRedirectPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist") ||
        HasChromiumRedirectPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist") ||
        HasChromiumRedirectPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist");

    private void InstallChromiumGuard()
    {
        InstallChromiumRedirectPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist");
        InstallChromiumRedirectPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist");
        InstallChromiumRedirectPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist");
        InstallChromiumRedirectPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist");
    }

    private void RemoveChromiumGuardIfUnused()
    {
        if (File.Exists(ReelsMarkerPath) || File.Exists(BlackFilterMarkerPath) || File.Exists(AdBlockMarkerPath))
        {
            return;
        }

        RemoveChromiumRedirectPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist");
        RemoveChromiumRedirectPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist");
        RemoveChromiumRedirectPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist");
        RemoveChromiumRedirectPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Microsoft\Edge\ExtensionInstallForcelist");
        RemoveChromiumGuardManagedPolicy();
    }

    private void WriteChromiumGuardManagedPolicy()
    {
        var reels = File.Exists(ReelsMarkerPath);
        var black = File.Exists(BlackFilterMarkerPath);
        var ads = File.Exists(AdBlockMarkerPath);

        WriteManagedPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Google\Chrome\3rdparty\extensions\" + RedirectExtensionId + @"\policy", reels, black, ads);
        WriteManagedPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Google\Chrome\3rdparty\extensions\" + RedirectExtensionId + @"\policy", reels, black, ads);
        WriteManagedPolicy(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge\3rdparty\extensions\" + RedirectExtensionId + @"\policy", reels, black, ads);
        WriteManagedPolicy(Registry.CurrentUser, @"SOFTWARE\Policies\Microsoft\Edge\3rdparty\extensions\" + RedirectExtensionId + @"\policy", reels, black, ads);
    }

    private static void WriteManagedPolicy(RegistryKey root, string subKey, bool reels, bool black, bool ads)
    {
        using var key = root.CreateSubKey(subKey, writable: true);
        key.SetValue("reelsRedirectEnabled", reels ? 1 : 0, RegistryValueKind.DWord);
        key.SetValue("blackFilterEnabled", black ? 1 : 0, RegistryValueKind.DWord);
        key.SetValue("blackFilterMode", black ? "strict" : "normal", RegistryValueKind.String);
        key.SetValue("adBlockEnabled", ads ? 1 : 0, RegistryValueKind.DWord);
    }

    private static void RemoveChromiumGuardManagedPolicy()
    {
        Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Policies\Google\Chrome\3rdparty\extensions\" + RedirectExtensionId, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"SOFTWARE\Policies\Google\Chrome\3rdparty\extensions\" + RedirectExtensionId, throwOnMissingSubKey: false);
        Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Policies\Microsoft\Edge\3rdparty\extensions\" + RedirectExtensionId, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"SOFTWARE\Policies\Microsoft\Edge\3rdparty\extensions\" + RedirectExtensionId, throwOnMissingSubKey: false);
    }

    private static bool HasChromiumPolicy(RegistryKey root, string subKey)
    {
        using var key = root.OpenSubKey(subKey);
        if (key == null)
        {
            return false;
        }

        return key.GetValueNames()
            .Where(x => int.TryParse(x, out _))
            .Select(x => key.GetValue(x)?.ToString() ?? string.Empty)
            .Any(x => ReelsPatterns.Contains(x));
    }

    private static bool HasChromiumRedirectPolicy(RegistryKey root, string subKey)
    {
        using var key = root.OpenSubKey(subKey);
        if (key == null)
        {
            return false;
        }

        return key.GetValueNames()
            .Where(x => int.TryParse(x, out _))
            .Select(x => key.GetValue(x)?.ToString() ?? string.Empty)
            .Any(x => x.StartsWith(RedirectExtensionId + ";", StringComparison.OrdinalIgnoreCase));
    }

    private void InstallChromiumRedirectPolicy(RegistryKey root, string subKey)
    {
        using var key = root.CreateSubKey(subKey, writable: true);
        var installValue = RedirectInstallValue();
        foreach (var name in key.GetValueNames().Where(x => int.TryParse(x, out _)))
        {
            var value = key.GetValue(name)?.ToString() ?? string.Empty;
            if (value.StartsWith(RedirectExtensionId + ";", StringComparison.OrdinalIgnoreCase))
            {
                key.SetValue(name, installValue, RegistryValueKind.String);
                return;
            }
        }

        var next = key.GetValueNames()
            .Where(x => int.TryParse(x, out _))
            .Select(int.Parse)
            .DefaultIfEmpty(0)
            .Max() + 1;
        key.SetValue(next.ToString(), installValue, RegistryValueKind.String);
    }

    private static void RemoveChromiumRedirectPolicy(RegistryKey root, string subKey)
    {
        using var key = root.OpenSubKey(subKey, writable: true);
        if (key == null)
        {
            return;
        }

        foreach (var name in key.GetValueNames().Where(x => int.TryParse(x, out _)).ToArray())
        {
            var value = key.GetValue(name)?.ToString() ?? string.Empty;
            if (value.StartsWith(RedirectExtensionId + ";", StringComparison.OrdinalIgnoreCase))
            {
                key.DeleteValue(name, throwOnMissingValue: false);
            }
        }
    }

    private static bool HasFirefoxPolicy()
    {
        foreach (var policyPath in FindFirefoxPolicyFiles())
        {
            var root = LoadJsonObject(policyPath);
            var policies = root["policies"] as JsonObject;
            var website = policies?["WebsiteFilter"] as JsonObject;
            var block = website?["Block"] as JsonArray;
            if (block == null)
            {
                continue;
            }

            if (block.Select(x => x?.GetValue<string>()).Any(x => !string.IsNullOrWhiteSpace(x) && ReelsPatterns.Contains(x)))
            {
                return true;
            }
        }

        return false;
    }

    private void InstallChromiumList(RegistryKey root, string subKey, string backupPath)
    {
        using var existing = root.OpenSubKey(subKey);
        if (!File.Exists(backupPath))
        {
            var backup = new List<PolicyValue>();
            if (existing != null)
            {
                foreach (var name in existing.GetValueNames().Where(x => int.TryParse(x, out _)))
                {
                    var value = existing.GetValue(name)?.ToString() ?? string.Empty;
                    if (!ReelsPatterns.Contains(value))
                    {
                        backup.Add(new PolicyValue(name, value));
                    }
                }
            }

            File.WriteAllText(backupPath, JsonSerializer.Serialize(backup));
        }

        using var key = root.CreateSubKey(subKey, writable: true);
        foreach (var name in key.GetValueNames().Where(x => int.TryParse(x, out _)).ToArray())
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }

        for (var i = 0; i < ReelsPatterns.Length; i++)
        {
            key.SetValue((i + 1).ToString(), ReelsPatterns[i], RegistryValueKind.String);
        }
    }

    private void RestoreChromiumList(RegistryKey root, string subKey, string backupPath)
    {
        root.DeleteSubKeyTree(subKey, throwOnMissingSubKey: false);
        if (!File.Exists(backupPath))
        {
            return;
        }

        var backup = JsonSerializer.Deserialize<List<PolicyValue>>(File.ReadAllText(backupPath)) ?? [];
        backup = backup.Where(x => !ReelsPatterns.Contains(x.Value)).ToList();
        if (backup.Count > 0)
        {
            using var key = root.CreateSubKey(subKey, writable: true);
            for (var i = 0; i < backup.Count; i++)
            {
                key.SetValue((i + 1).ToString(), backup[i].Value, RegistryValueKind.String);
            }
        }

        File.Delete(backupPath);
    }

    private void InstallFirefoxPolicies()
    {
        foreach (var dir in FindFirefoxInstallDirs())
        {
            var distribution = Path.Combine(dir, "distribution");
            Directory.CreateDirectory(distribution);
            var policyPath = Path.Combine(distribution, "policies.json");
            var root = LoadJsonObject(policyPath);
            var policies = GetOrCreateObject(root, "policies");
            var website = GetOrCreateObject(policies, "WebsiteFilter");
            var block = website["Block"] as JsonArray ?? new JsonArray();
            var existing = block.Select(x => x?.GetValue<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.Ordinal);
            foreach (var pattern in ReelsPatterns)
            {
                if (existing.Add(pattern))
                {
                    block.Add(pattern);
                }
            }

            website["Block"] = block;
            File.WriteAllText(policyPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private void RemoveFirefoxPolicies()
    {
        foreach (var policyPath in FindFirefoxPolicyFiles())
        {
            var root = LoadJsonObject(policyPath);
            var policies = root["policies"] as JsonObject;
            var website = policies?["WebsiteFilter"] as JsonObject;
            var block = website?["Block"] as JsonArray;
            if (block == null)
            {
                continue;
            }

            var remaining = block
                .Select(x => x?.GetValue<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x) && !ReelsPatterns.Contains(x))
                .ToArray();

            if (remaining.Length == 0)
            {
                website!.Remove("Block");
                policies!.Remove("WebsiteFilter");
            }
            else
            {
                website!["Block"] = new JsonArray(remaining.Select(x => JsonValue.Create(x)).ToArray());
            }

            File.WriteAllText(policyPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private static IEnumerable<string> FindFirefoxPolicyFiles()
    {
        return FindFirefoxInstallDirs()
            .Select(x => Path.Combine(x, "distribution", "policies.json"))
            .Where(File.Exists);
    }

    private static IEnumerable<string> FindFirefoxInstallDirs()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Mozilla Firefox"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Mozilla Firefox"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mozilla Firefox")
        };

        return candidates.Where(x => File.Exists(Path.Combine(x, "firefox.exe"))).Distinct();
    }

    private static JsonObject LoadJsonObject(string path)
    {
        if (!File.Exists(path))
        {
            return new JsonObject();
        }

        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new JsonObject();
        }
        catch
        {
            File.Copy(path, path + ".bak", overwrite: true);
            return new JsonObject();
        }
    }

    private static JsonObject GetOrCreateObject(JsonObject parent, string name)
    {
        if (parent[name] is JsonObject existing)
        {
            return existing;
        }

        var created = new JsonObject();
        parent[name] = created;
        return created;
    }

    private static async Task RunPowerShellAsync(string script, params string[] arguments)
    {
        var path = Path.Combine(Path.GetTempPath(), "blokator-" + Guid.NewGuid().ToString("N") + ".ps1");
        await File.WriteAllTextAsync(path, script);
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-ExecutionPolicy");
            startInfo.ArgumentList.Add("Bypass");
            startInfo.ArgumentList.Add("-File");
            startInfo.ArgumentList.Add(path);
            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Cannot start PowerShell.");
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(((await outputTask) + " " + (await errorTask)).Trim());
            }
        }
        finally
        {
            try
            {
                File.Delete(path);
            }
            catch
            {
            }
        }
    }

    private sealed record PolicyValue(string Name, string Value);
}
