namespace ScholarTrack.Services;

public static class FileStorage
{
    // Validates and saves an upload. Returns an error message, or null with the stored and original names.
    public static async Task<(string? Error, string Stored, string Original)> SaveAsync(IFormFile? file, string contentRoot)
    {
        var error = UploadRules.Validate(file?.FileName, file?.Length ?? 0);
        if (error != null || file == null) return (error ?? "Choose a file to upload.", string.Empty, string.Empty);

        var folder = Path.Combine(contentRoot, "Uploads");
        Directory.CreateDirectory(folder);
        var stored = Guid.NewGuid().ToString("N") + Path.GetExtension(file.FileName).ToLowerInvariant();
        await using (var stream = File.Create(Path.Combine(folder, stored)))
        {
            await file.CopyToAsync(stream);
        }

        var original = Path.GetFileName(file.FileName);
        if (original.Length > 255) original = original[..255];
        return (null, stored, original);
    }
}
