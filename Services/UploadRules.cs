namespace ScholarTrack.Services;

public static class UploadRules
{
    public const long MaxBytes = 5 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = { ".pdf", ".jpg", ".png" };

    // Returns an error message, or null when the file is acceptable.
    public static string? Validate(string? fileName, long length)
    {
        if (string.IsNullOrWhiteSpace(fileName) || length <= 0) return "Choose a file to upload.";

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension)) return "Only .pdf, .jpg and .png files are allowed.";

        if (length > MaxBytes) return "The file is larger than 5 MB.";
        return null;
    }
}
