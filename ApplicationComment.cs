using System.ComponentModel.DataAnnotations;

namespace ScholarTrack.Models;

public class ApplicationComment
{
    [Key]
    public int CommentId { get; set; }

    public int ApplicationId { get; set; }
    public ScholarApplication? Application { get; set; }

    public string UserId { get; set; } = string.Empty;

    [StringLength(256)]
    public string AuthorName { get; set; } = string.Empty;

    [StringLength(20)]
    public string AuthorRole { get; set; } = string.Empty;

    [StringLength(1000)]
    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
