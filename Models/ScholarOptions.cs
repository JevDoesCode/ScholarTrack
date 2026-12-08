namespace ScholarTrack.Models;

// Fixed lists and values used by forms and rules.
public static class ScholarOptions
{
    public const string CurrentTerm = "1st Sem 2026-2027";
    public const string GradeProofType = "Term grade proof";
    public static readonly DateTime GradeDeadline = new(2026, 12, 5);

    public static readonly string[] RequiredDocuments = { "Certificate of Registration", "Grade Slip" };
    public static readonly string[] DocumentTypes = { "Certificate of Registration", "Grade Slip", "Other supporting document" };
}
