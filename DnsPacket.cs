using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

public sealed record DnsQuestion(string Domain, ushort Type);

public static class DnsPacket
{
    public static bool TryReadQuestion(byte[] message, out DnsQuestion question)
    {
        question = new DnsQuestion(string.Empty, 0);
        if (message.Length < 12)
        {
            return false;
        }

        var offset = 12;
        if (!TryReadName(message, ref offset, out var domain) || offset + 4 > message.Length)
        {
            return false;
        }

        question = new DnsQuestion(domain, BinaryPrimitives.ReadUInt16BigEndian(message.AsSpan(offset, 2)));
        return true;
    }

    public static byte[] CreateNxDomain(byte[] request) => CreateError(request, 3);

    public static byte[] CreateServFail(byte[] request) => CreateError(request, 2);

    public static byte[] CreateNoData(byte[] request) => CreateError(request, 0);

    public static byte[] CreateAddressResponse(byte[] request, DnsQuestion question, IPAddress address)
    {
        var expectedType = address.AddressFamily == AddressFamily.InterNetwork ? (ushort)1 : (ushort)28;
        if (question.Type != expectedType)
        {
            return CreateNoData(request);
        }

        if (!TryQuestionEnd(request, out var questionEnd))
        {
            return CreateServFail(request);
        }

        var addressBytes = address.GetAddressBytes();
        var response = new byte[questionEnd + 16 + addressBytes.Length];
        request.AsSpan(0, questionEnd).CopyTo(response);

        response[2] = (byte)(0x80 | (request[2] & 0x01));
        response[3] = 0x80;
        response[6] = 0;
        response[7] = 1;
        response[8] = response[9] = response[10] = response[11] = 0;

        var offset = questionEnd;
        response[offset++] = 0xC0;
        response[offset++] = 0x0C;
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(offset, 2), expectedType);
        offset += 2;
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(offset, 2), 1);
        offset += 2;
        BinaryPrimitives.WriteUInt32BigEndian(response.AsSpan(offset, 4), 300);
        offset += 4;
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(offset, 2), (ushort)addressBytes.Length);
        offset += 2;
        addressBytes.CopyTo(response.AsSpan(offset));

        return response;
    }

    public static byte[] BuildQuery(string domain)
    {
        var labels = domain.Split('.', StringSplitOptions.RemoveEmptyEntries);
        using var stream = new MemoryStream();
        Span<byte> header = stackalloc byte[12];
        BinaryPrimitives.WriteUInt16BigEndian(header[..2], (ushort)Random.Shared.Next(1, ushort.MaxValue));
        header[2] = 0x01;
        header[5] = 0x01;
        stream.Write(header);

        foreach (var label in labels)
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            stream.WriteByte((byte)bytes.Length);
            stream.Write(bytes);
        }

        stream.WriteByte(0);
        Span<byte> tail = stackalloc byte[4];
        BinaryPrimitives.WriteUInt16BigEndian(tail[..2], 1);
        BinaryPrimitives.WriteUInt16BigEndian(tail[2..], 1);
        stream.Write(tail);
        return stream.ToArray();
    }

    public static bool IsResponse(byte[] message) => message.Length >= 12 && (message[2] & 0x80) == 0x80;

    public static int GetResponseCode(byte[] message) => message.Length >= 12 ? message[3] & 0x0F : -1;

    public static bool IsSuccessfulAnswer(byte[] message)
    {
        if (!IsResponse(message) || GetResponseCode(message) != 0)
        {
            return false;
        }

        return BinaryPrimitives.ReadUInt16BigEndian(message.AsSpan(6, 2)) > 0;
    }

    private static byte[] CreateError(byte[] request, byte rcode)
    {
        var response = request.ToArray();
        if (response.Length < 12)
        {
            return response;
        }

        response[2] = (byte)(0x80 | (request[2] & 0x01));
        response[3] = (byte)(0x80 | (rcode & 0x0F));
        response[6] = response[7] = response[8] = response[9] = response[10] = response[11] = 0;
        return response;
    }

    private static bool TryQuestionEnd(byte[] message, out int questionEnd)
    {
        questionEnd = 0;
        var offset = 12;
        if (!TryReadName(message, ref offset, out _) || offset + 4 > message.Length)
        {
            return false;
        }

        questionEnd = offset + 4;
        return true;
    }

    private static bool TryReadName(byte[] message, ref int offset, out string domain)
    {
        domain = string.Empty;
        var labels = new List<string>();
        var current = offset;
        var jumped = false;

        for (var jumps = 0; jumps < 64 && current < message.Length; jumps++)
        {
            var length = message[current++];
            if (length == 0)
            {
                if (!jumped)
                {
                    offset = current;
                }

                domain = string.Join('.', labels);
                return labels.Count > 0;
            }

            if ((length & 0xC0) == 0xC0)
            {
                if (current >= message.Length)
                {
                    return false;
                }

                var pointer = ((length & 0x3F) << 8) | message[current++];
                if (!jumped)
                {
                    offset = current;
                }

                current = pointer;
                jumped = true;
                continue;
            }

            if ((length & 0xC0) != 0 || current + length > message.Length)
            {
                return false;
            }

            labels.Add(Encoding.ASCII.GetString(message, current, length));
            current += length;
        }

        return false;
    }
}
