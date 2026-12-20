using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ZHAtlas.Storage;

public static class ReleaseFeed
{
    public const string Repo = "https://github.com/Zhayphir/ZH-Atlas/releases";
    public const string Setup = "ZHAtlas-Setup-win-x64.exe";
    public const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAETG15oTYxWB197zLFrUlzA7kHAkOQBsEerAYKndFvIrs99iJcLr6o69fwMPuY5WMsBww/XPasF7S2Wyfvp0KO6Q==";

    static Version? Parse(string value)
    {
        var m = Regex.Match(value, @"\A([0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6})(?:-preview\.([0-9]{1,6}))?\z");
        return m.Success ? Version.Parse(m.Groups[1].Value + "." + (m.Groups[2].Success ? m.Groups[2].Value : "2147483647")) : null;
    }

    public static string? Latest(string xml, string current)
    {
        var installed = Parse(current);
        if (installed == null) return null;
        XNamespace atom = "http://www.w3.org/2005/Atom";
        const string prefix = Repo + "/tag/v";
        return XDocument.Parse(xml).Root?.Elements(atom + "entry").Elements(atom + "link")
            .Select(e => (string?)e.Attribute("href") ?? "")
            .Where(s => s.StartsWith(prefix, StringComparison.Ordinal))
            .Select(s => s[prefix.Length..])
            .Where(s => Parse(s) > installed && (current.Contains('-') || !s.Contains('-')))
            .OrderByDescending(Parse).FirstOrDefault();
    }

    public static string Verify(string version, string manifest)
    {
        var fields = manifest.TrimEnd('\r','\n').Split(' ');
        if (fields.Length != 3 || fields[0] != version || Parse(version) == null ||
            !Regex.IsMatch(fields[1], @"\A[A-F0-9]{64}\z")) throw new InvalidDataException("Update metadata");
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
        if (!key.VerifyData(Encoding.ASCII.GetBytes($"ZHAtlas/win-x64/{version}/{fields[1]}"),
            Convert.FromBase64String(fields[2]), HashAlgorithmName.SHA256))
            throw new CryptographicException("Update signature");
        return fields[1];
    }
}
