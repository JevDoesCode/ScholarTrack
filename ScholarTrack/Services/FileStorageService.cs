namespace ScholarTrack.Services;

public record UploadResult(string? StoredName, string OriginalName, long Size, string? Error)
{
    public bool Ok => Error == null && StoredName != null;
}

/// <summary>Stores validated PDF/JPG/PNG uploads in a local server folder (outside wwwroot).</summary>
public class FileStorageService
{
    private readonly string _root;

    public FileStorageService(IWebHostEnvironment env, IConfiguration config)
    {
        var folder = config["Storage:UploadsFolder"] ?? "Uploads";
        _root = Path.IsPathRooted(folder) ? folder : Path.Combine(env.ContentRootPath, folder);
        Directory.CreateDirectory(_root);
    }

    /// <summary>Checks extension, size and file signature without saving anything.</summary>
    public async Task<string?> ValidateAsync(IFormFile? file)
    {
        if (file == null) return "Please choose a file to upload.";
        var error = FileRules.Validate(file.FileName, file.Length);
        if (error != null) return error;

        var ext = Path.GetExtension(file.FileName);
        var header = new byte[8];
        await using var s = file.OpenReadStream();
        int read = await s.ReadAsync(header.AsMemory(0, header.Length));
        if (!FileRules.SignatureMatches(ext, header.AsSpan(0, read).ToArray()))
            return "The file content does not match its extension.";
        return null;
    }

    public async Task<UploadResult> SaveAsync(IFormFile? file)
    {
        var error = await ValidateAsync(file);
        if (error != null || file == null)
            return new UploadResult(null, file?.FileName ?? "", 0, error);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var stored = Guid.NewGuid().ToString("N") + ext;
        var path = Path.Combine(_root, stored);
        await using (var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        {
            await file.CopyToAsync(fs);
        }

        var original = Path.GetFileName(file.FileName);
        if (original.Length > 255) original = original[^255..];
        return new UploadResult(stored, original, file.Length, null);
    }

    public Stream? Open(string? storedName)
    {
        if (string.IsNullOrWhiteSpace(storedName)) return null;
        if (!string.Equals(Path.GetFileName(storedName), storedName, StringComparison.Ordinal)) return null;
        var path = Path.Combine(_root, storedName);
        return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }
}
