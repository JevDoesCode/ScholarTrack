using Microsoft.AspNetCore.Identity;

namespace ScholarTrack.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public string? StudentId { get; set; }
}
