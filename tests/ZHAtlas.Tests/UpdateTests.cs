using Xunit;
using ZHAtlas.Storage;
using System.Security.Cryptography;

public class UpdateTests
{
    static string Feed(params string[] versions) =>
        "<feed xmlns='http://www.w3.org/2005/Atom'>" + string.Concat(versions.Select(v =>
          $"<entry><link href='{ReleaseFeed.Repo}/tag/v{v}'/></entry>")) + "</feed>";

    [Fact]
    public void ChannelAndOrder()
    {
        var feed = Feed("1.0.1-preview.10", "2.0.0/other", "1.0.1-preview.2", "1.0.0");
        Assert.Equal("1.0.1-preview.10", ReleaseFeed.Latest(feed, "1.0.1-preview.9"));
        Assert.Equal("1.0.0", ReleaseFeed.Latest(feed, "0.9.9"));
        Assert.Null(ReleaseFeed.Latest(feed, "1.0.0"));
        Assert.Null(ReleaseFeed.Latest(feed, "1.0.1-preview.10"));
        Assert.Null(ReleaseFeed.Latest(feed.Replace("github.com", "other.test"), "0.0.1"));
        Assert.Equal("1.0.1", ReleaseFeed.Latest(Feed("1.0.1"), "1.0.1-preview.10"));
    }

    [Fact]
    public void SignatureBindsVersionAndHash()
    {
        var hash = new string('A', 64);
        var signed = "0.0.1 " + hash + " 6e4F7kiPNzzuc7O5dHbjlB9v8qlhxK0kRmscNSTH0khQAwzp+poFkven8hzdz1tjnCXbgiPYlVAR8Z72RNlhrg==";
        Assert.Equal(hash, ReleaseFeed.Verify("0.0.1", signed + "\r\n"));
        Assert.Throws<CryptographicException>(() => ReleaseFeed.Verify("0.0.1", signed.Replace(hash, new string('B',64))));
        Assert.Throws<CryptographicException>(() => ReleaseFeed.Verify("0.0.2", signed.Replace("0.0.1","0.0.2")));
        Assert.Throws<InvalidDataException>(() => ReleaseFeed.Verify("0.0.2", signed));
    }
}
