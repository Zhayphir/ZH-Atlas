using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace ZHAtlas.App;

internal sealed class Updates
{
    static readonly string Cache = Path.Combine(Data, "Updates");
    static readonly string Installer = Path.Combine(Cache, ReleaseFeed.Setup);
    static readonly string Current = typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
    readonly CancellationTokenSource stop = new();
    FileStream? ready;
    bool closing;

    public static Updates? Start()
    {
        var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ZH Atlas");
        if (!string.Equals(Path.TrimEndingDirectorySeparator(Root), target, StringComparison.OrdinalIgnoreCase)
            || !File.Exists(Path.Combine(target, "Uninstall.exe"))) return null;
        var service = new Updates();
        _ = Task.Run(service.Check);
        return service;
    }

    static void Log(string message)
    {
        try { File.WriteAllText(Path.Combine(Cache, "status.txt"), $"{DateTimeOffset.Now:u} {message}"); }
        catch (Exception ex) { Trace.TraceWarning(ex.Message); }
    }

    static async Task Download(HttpClient client, string url, Stream output, long limit, CancellationToken ct)
    {
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("Update size");
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[65536];
        int count;
        while ((count = await input.ReadAsync(buffer, ct)) > 0)
        {
            if ((limit -= count) < 0) throw new InvalidDataException("Update size");
            await output.WriteAsync(buffer.AsMemory(0, count), ct);
        }
    }

    static async Task<string> Read(HttpClient client, string url, int limit, CancellationToken ct)
    {
        using var stream = new MemoryStream();
        await Download(client, url, stream, limit, ct);
        return Encoding.UTF8.GetString(stream.ToArray()).TrimStart('\uFEFF');
    }

    async Task Check()
    {
        try
        {
            Directory.CreateDirectory(Cache);
            using var lease = File.Open(Path.Combine(Cache, "check.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ZHAtlas/" + Current);
            stop.CancelAfter(TimeSpan.FromMinutes(30));
            var ct = stop.Token;
            var feed = await Read(client, ReleaseFeed.Repo + ".atom", 2097152, ct);
            var version = ReleaseFeed.Latest(feed, Current);
            if (version == null)
            {
                File.Delete(Installer);
                File.Delete(Installer + ".part");
                Log("Current " + Current);
                return;
            }
            var url = $"{ReleaseFeed.Repo}/download/v{version}/";
            var expected = ReleaseFeed.Verify(version, await Read(client, url + "update.txt", 1024, ct));
            var cached = false;
            if (File.Exists(Installer))
            {
                using var old = File.OpenRead(Installer);
                cached = Convert.ToHexString(await SHA256.HashDataAsync(old, ct)) == expected;
            }
            if (!cached)
            {
                var part = Installer + ".part";
                await using (var file = File.Open(part, FileMode.Create, FileAccess.Write, FileShare.None))
                    await Download(client, url + ReleaseFeed.Setup, file, 1024L * 1024 * 1024, ct);
                File.Move(part, Installer, true);
            }
            // Hold the verified file against replacement until CreateProcess returns.
            var verified = File.OpenRead(Installer);
            try
            {
                if (Convert.ToHexString(await SHA256.HashDataAsync(verified, ct)) != expected)
                    throw new CryptographicException("Installer digest");
                lock (stop)
                {
                    if (closing) return;
                    ready = verified;
                    Log("Ready " + version);
                }
            }
            finally { if (ready != verified) verified.Dispose(); }
        }
        catch (Exception ex) { Log("Deferred " + ex.GetType().Name + " " + ex.Message); }
    }

    public void Finish()
    {
        lock (stop)
        {
            closing = true;
            stop.Cancel();
            if (ready == null) return;
            try
            {
                using var setup = Process.Start(new ProcessStartInfo(Installer, "/S /UPDATE")
                    { UseShellExecute = false, WorkingDirectory = Cache });
                Log("Started " + setup?.Id);
            }
            catch (Exception ex) { Log(ex.Message); }
            finally { ready.Dispose(); }
        }
    }
}
