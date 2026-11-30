using System.Buffers.Binary;
using System.Text;

namespace JackiVpn.Domain.Bar;

public static class AncsProtocol
{
    public const string Service = "7905f431-b5ce-4e99-a40f-4b1e122d00d0";
    public const string Source = "9fbf120d-6301-42d9-8c58-25e699a21dbd";
    public const string Control = "69d1d8f3-45e1-49a8-9821-9bbdfdaad9d9";
    public const string Data = "22eac6e9-24d6-4bb5-be44-b36ace7c7bfb";
    public static byte[] Request(uint uid)
    {
        var bytes = new byte[] { 0,0,0,0,0, 0, 1,160,0, 3,240,0 };
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(1), uid); return bytes;
    }
    public static bool TryRead(ReadOnlySpan<byte> bytes, uint uid, out PhoneNotice? notice)
    {
        notice = null;
        if (bytes.Length < 5 || bytes.Length > 8192 || bytes[0] != 0 || BinaryPrimitives.ReadUInt32LittleEndian(bytes[1..]) != uid) { return false; }
        var attrs = new Dictionary<byte, string>(); var offset = 5;
        while (offset + 3 <= bytes.Length)
        {
            var id = bytes[offset]; var length = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(offset+1)..]); offset += 3;
            if (length > 4096 || offset + length > bytes.Length) { return false; }
            attrs[id] = new string(Encoding.UTF8.GetString(bytes.Slice(offset, length)).Where(c => !char.IsControl(c)).ToArray()); offset += length;
        }
        if (offset != bytes.Length || !attrs.ContainsKey(0) || !attrs.ContainsKey(1) || !attrs.ContainsKey(3)) { return false; }
        notice = new(uid.ToString(System.Globalization.CultureInfo.InvariantCulture), attrs[0], attrs[1], attrs[3], DateTimeOffset.UtcNow); return true;
    }
}
