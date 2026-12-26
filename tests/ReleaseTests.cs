using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using TelaFlow;

public static class ReleaseTests
{
    private sealed class GitHub(string? metadata, byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (metadata == null) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            HttpContent body = request.RequestUri!.Host == "api.github.com"
                ? new StringContent(metadata) : new ByteArrayContent(content);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = body });
        }
    }

    public static void Run()
    {
        var directory = Directory.CreateTempSubdirectory("TelaFlow-release-");
        try
        {
            var exe = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TelaFlow.exe"));
            var sha = Convert.ToHexString(SHA256.HashData(exe));
            var version = typeof(ReleaseClient).Assembly.GetName().Version!.ToString(3);
            string Metadata(string? tag = null, string? digest = null, bool prerelease = false,
                string host = "github.com", long? length = null)
            {
                tag ??= "v" + version;
                return JsonSerializer.Serialize(new
                {
                    tag_name = tag, draft = false, prerelease,
                    assets = new[] { new
                    {
                        name = "TelaFlow.exe", state = "uploaded", size = length ?? exe.Length,
                        digest = digest ?? "sha256:" + sha.ToLowerInvariant(),
                        browser_download_url = $"https://{host}/joaovperin/TelaFlow/releases/download/{tag}/TelaFlow.exe"
                    } }
                });
            }

            UpdatePackage? Fetch(string? metadata, string current = "0.0.0")
            {
                using var client = new HttpClient(new GitHub(metadata, exe));
                return ReleaseClient.DownloadAsync(client, Version.Parse(current), directory.FullName, CancellationToken.None)
                    .GetAwaiter().GetResult();
            }
            if (Fetch(null) != null || Fetch(Metadata(), version) != null || Fetch(Metadata("v0.0.1"), version) != null ||
                Fetch(Metadata(prerelease: true)) != null || Fetch(Metadata("v9.9.9-rc")) != null)
                throw new Exception("Release inelegível aceita.");
            foreach (var metadata in new[] { Metadata(digest: ""), Metadata(digest: "sha256:" + new string('0', 64)),
                         Metadata(host: "example.org"), Metadata("v9.9.9"), Metadata(length: long.MaxValue) })
            {
                try { Fetch(metadata); throw new Exception("Download inválido aceito."); }
                catch (InvalidDataException) { }
                if (directory.EnumerateFiles().Any()) throw new Exception("Arquivo inválido mantido.");
            }
            var package = Fetch(Metadata());
            if (package?.Version.ToString() != version || package.Sha256 != sha ||
                !File.ReadAllBytes(package.Path).SequenceEqual(exe))
                throw new Exception("Falha na atualização simulada.");
            Console.WriteLine("OK  GitHub simulado, elegibilidade, origem, tamanho, hash, versão e limpeza");
        }
        finally { directory.Delete(true); }
    }
}
