namespace CpHub.Infrastructure.Shared.Files;

/// <summary>Stores uploaded files outside the web root (spec 3.7, 3.10). Keys are opaque strings.</summary>
public interface IFileStorage
{
    /// <summary>Saves the content and returns the key to open or delete it later.</summary>
    Task<string> SaveAsync(Stream content, string fileName, CancellationToken ct = default);

    /// <summary>Opens a stored file for reading, or null when the key is unknown.</summary>
    Task<Stream?> OpenAsync(string key, CancellationToken ct = default);

    Task DeleteAsync(string key, CancellationToken ct = default);
}

public sealed class FileStorageOptions
{
    public const string Section = "Storage";

    /// <summary>Root folder. Relative paths are resolved against the app's content root.</summary>
    public string Root { get; set; } = "App_Data/uploads";
}
