using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TelaFlow;

internal record UpdatePackage(Version Version, string Path, string Sha256);

internal static class ReleaseClient
{
    private const string Repository = "joaovperin/TelaFlow";
    private const string Latest = $"https://api.github.com/repos/{Repository}/releases/latest";
    private const long MaxBytes = 350L * 1024 * 1024;
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        ConnectTimeout = TimeSpan.FromSeconds(15),
        UseCookies = false
    })
    {
        DefaultRequestHeaders = { { "User-Agent", "TelaFlow-Updater" } },
        MaxResponseContentBufferSize = 2 * 1024 * 1024
    };

    internal static Task<UpdatePackage?> DownloadAsync(Version current, string directory, CancellationToken token)
        => DownloadAsync(Client, current, directory, token);

    internal static async Task<UpdatePackage?> DownloadAsync(HttpClient client, Version current,
        string directory, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        var ct = timeout.Token;
        using var response = await client.GetAsync(Latest, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null; // Ainda sem release pública.
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
        var release = json.RootElement;
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) return null;
        var tag = release.GetProperty("tag_name").GetString();
        if (tag is null || !tag.StartsWith('v') || !Version.TryParse(tag[1..], out var version) ||
            version.Build < 0 || version.Revision >= 0 || $"v{version}" != tag || version <= current) return null;

        var asset = release.GetProperty("assets").EnumerateArray()
            .Single(a => a.GetProperty("name").GetString() == "TelaFlow.exe");
        var url = $"https://github.com/{Repository}/releases/download/{tag}/TelaFlow.exe";
        var digest = asset.GetProperty("digest").GetString() ?? "";
        var size = asset.GetProperty("size").GetInt64();
        if (asset.GetProperty("browser_download_url").GetString() != url ||
            asset.GetProperty("state").GetString() != "uploaded" ||
            size is <= 0 or > MaxBytes || !Regex.IsMatch(digest, @"\Asha256:[0-9A-Fa-f]{64}\z"))
            throw new InvalidDataException("Metadados da atualização inválidos.");

        using var download = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        download.EnsureSuccessStatusCode();
        if (download.Content.Headers.ContentLength is long length && length != size)
            throw new InvalidDataException("Tamanho de atualização incorreto.");
        await using var input = await download.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(Path.GetFullPath(directory), $"TelaFlow-{Guid.NewGuid():N}.exe");
        bool created = false;
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                created = true;
                var buffer = new byte[81920];
                long total = 0;
                int count;
                while ((count = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) != 0)
                {
                    total += count;
                    if (total > size) throw new InvalidDataException("Download excedeu o tamanho anunciado.");
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), ct).ConfigureAwait(false);
                }
                if (total != size) throw new InvalidDataException("Download incompleto.");
            }
            var actual = Convert.ToHexString(hash.GetHashAndReset());
            if (!actual.Equals(digest[7..], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SHA-256 da atualização incorreto.");
            var file = FileVersionInfo.GetVersionInfo(path);
            if (file.ProductName != "TelaFlow" || file.FilePrivatePart != 0 ||
                new Version(file.FileMajorPart, file.FileMinorPart, file.FileBuildPart) != version)
                throw new InvalidDataException("Produto ou versão incompatível com a release.");
            ct.ThrowIfCancellationRequested();
            return new UpdatePackage(version, path, actual);
        }
        catch
        {
            if (created) File.Delete(path);
            throw;
        }
    }
}
