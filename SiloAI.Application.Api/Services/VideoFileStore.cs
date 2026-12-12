using Microsoft.Extensions.Options;

namespace SiloAI.Application.Api.Services;

/// <summary>Where the files of video jobs live (inputs until a job is sent, outputs for good).</summary>
public interface IVideoFileStore
{
    Task SaveAsync(string name, byte[] data, CancellationToken cancellationToken);

    Task<byte[]> ReadAsync(string name, CancellationToken cancellationToken);

    /// <summary>A writable stream for a new file (the finished video is streamed straight to disk).</summary>
    Stream OpenWrite(string name);

    /// <summary>A readable stream, or null when the file does not exist.</summary>
    Stream? OpenRead(string name);

    long? SizeOf(string name);

    /// <summary>Deletes a file if it exists; never throws for a missing file.</summary>
    void Delete(string? name);
}

/// <summary>Disk implementation. Names are server-generated; anything with a path part is refused.</summary>
public sealed class DiskVideoFileStore : IVideoFileStore
{
    private readonly string _root;

    public DiskVideoFileStore(IOptions<VideoGenerationOptions> options)
    {
        _root = options.Value.ResolveStoragePath();
        Directory.CreateDirectory(_root);
    }

    private string PathOf(string name)
    {
        // Only plain file names: no directories, no "..".
        if (string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name))
            throw new ArgumentException("Invalid file name.", nameof(name));

        return Path.Combine(_root, name);
    }

    public Task SaveAsync(string name, byte[] data, CancellationToken cancellationToken)
        => File.WriteAllBytesAsync(PathOf(name), data, cancellationToken);

    public Task<byte[]> ReadAsync(string name, CancellationToken cancellationToken)
        => File.ReadAllBytesAsync(PathOf(name), cancellationToken);

    public Stream OpenWrite(string name)
        => new FileStream(PathOf(name), FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

    public Stream? OpenRead(string name)
    {
        var path = PathOf(name);

        return File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null;
    }

    public long? SizeOf(string name)
    {
        var path = PathOf(name);

        return File.Exists(path) ? new FileInfo(path).Length : null;
    }

    public void Delete(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;

        var path = PathOf(name);

        if (File.Exists(path))
            File.Delete(path);
    }
}
