using System.ComponentModel.DataAnnotations;

namespace ScholarTrack.Models;

public class ApplicationDocument
{
    [Key]
    public int DocumentId { get; set; }

    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }

    [StringLength(60)]
    public string DocumentType { get; set; } = string.Empty;

    [StringLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    [StringLength(255)]
    public string StoredFileName { get; set; } = string.Empty;

    public bool IsVerified { get; set; }
    public string? VerifiedBy { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }
}
