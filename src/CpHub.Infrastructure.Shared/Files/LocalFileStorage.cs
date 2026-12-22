using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CpHub.Infrastructure.Shared.Files;

/// <summary>
/// <see cref="IFileStorage"/> on a local folder. The key is "yyyy/MM/{guid}{ext}": the original name is never
/// used as a path, so a crafted file name cannot escape the root folder.
/// </summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IOptions<FileStorageOptions> options, IHostEnvironment env)
    {
        var configured = options.Value.Root;
        _root = Path.GetFullPath(Path.IsPathRooted(configured) ? configured : Path.Combine(env.ContentRootPath, configured));
    }

    public async Task<string> SaveAsync(Stream content, string fileName, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(Path.GetFileName(fileName ?? string.Empty)).ToLowerInvariant();
        if (ext.Length > 10 || ext.Any(c => !char.IsLetterOrDigit(c) && c != '.'))
            ext = string.Empty;

        var now = DateTime.UtcNow;
        var key = $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{ext}";
        var path = Resolve(key)!;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        await content.CopyToAsync(file, ct);
        return key;
    }

    public Task<Stream?> OpenAsync(string key, CancellationToken ct = default)
    {
        var path = Resolve(key);
        Stream? stream = path is not null && File.Exists(path) ? File.OpenRead(path) : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var path = Resolve(key);
        if (path is not null && File.Exists(path))
            File.Delete(path);
        return Task.CompletedTask;
    }

    /// <summary>Maps a key to a full path, or null when it would leave the root folder.</summary>
    private string? Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;
        var full = Path.GetFullPath(Path.Combine(_root, key));
        return full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? full : null;
    }
}
