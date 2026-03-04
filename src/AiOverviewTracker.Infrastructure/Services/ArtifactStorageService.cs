using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AiOverviewTracker.Application.Abstractions;
using AiOverviewTracker.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace AiOverviewTracker.Infrastructure.Services;

public sealed class ArtifactStorageService(IOptions<ArtifactsOptions> options) : IArtifactStorage
{
    private readonly string _root = Environment.GetEnvironmentVariable("ARTIFACTS_ROOT") ?? options.Value.Root;

    public string BuildRelativePath(Guid runId, string host, string query, string fileName)
    {
        var queryHash = QueryHash(query);
        return Path.Combine(runId.ToString(), host, queryHash, fileName).Replace('\\', '/');
    }

    public async Task<string> SaveScreenshotAsync(Guid runId, string host, string query, byte[] screenshot, CancellationToken ct)
    {
        var relative = BuildRelativePath(runId, host, query, "screenshot.jpeg");
        var full = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllBytesAsync(full, screenshot, ct);
        return relative;
    }

    public async Task<string> SaveMetaAsync(Guid runId, string host, string query, object meta, CancellationToken ct)
    {
        var relative = BuildRelativePath(runId, host, query, "meta.json");
        var full = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var json = JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(full, json, Encoding.UTF8, ct);
        return relative;
    }

    private static string QueryHash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input.Trim().ToLowerInvariant()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
