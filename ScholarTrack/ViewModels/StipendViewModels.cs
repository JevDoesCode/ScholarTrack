using ScholarTrack.Models;

namespace ScholarTrack.ViewModels;

public class FundRow
{
    public int ProgramId { get; init; }
    public string Name { get; init; } = "";
    public decimal Total { get; init; }
    public decimal Allocated { get; init; }
    public decimal Disbursed { get; init; }
    public decimal Remaining => Total - Disbursed;
    public int UsedPct => Total <= 0 ? 0 : (int)Math.Min(100, Math.Round(Disbursed / Total * 100m, 0));
}

public class StipendRow
{
    public int DisbursementId { get; init; }
    public string Name { get; init; } = "";
    public string StudentId { get; init; } = "";
    public string Program { get; init; } = "";
    public string Term { get; init; } = "";
    public decimal Amount { get; init; }
    public string Status { get; init; } = "";
    public string? HoldReason { get; init; }
    public int? BillingId { get; init; }
    public bool HasReceipt { get; init; }
    public DateTime? ReleasedAt { get; init; }
}

public class StatementRow
{
    public BillingStatement Statement { get; init; } = null!;
    public int Count { get; init; }
}

public class StipendsVM
{
    public string Tab { get; init; } = "stipends";
    public List<FundRow> Funds { get; init; } = new();
    public Helpers.PagedList<StipendRow> Stipends { get; init; } = new();
    public string Term { get; init; } = "";
    public string? Status { get; init; }
    public List<string> TermOptions { get; init; } = new();
    public List<ScholarshipProgram> Programs { get; init; } = new();
    public string DefaultTerm { get; init; } = "";

    public int CountAll { get; init; }
    public int CountPending { get; init; }
    public int CountOnHold { get; init; }
    public int CountReleased { get; init; }

    // Statement preview card
    public int PreviewProgramId { get; init; }
    public string PreviewTerm { get; init; } = "";
    public int PreviewCount { get; init; }
    public decimal PreviewTotal { get; init; }
    public decimal PreviewUnit { get; init; }
    public bool PreviewSameAmount { get; init; }

    // Billing tab
    public List<StatementRow> Statements { get; init; } = new();
    public StatementRow? Selected { get; init; }
    public List<StipendRow> SelectedItems { get; init; } = new();
}

public class MyStipendsVM
{
    public List<Disbursement> Items { get; init; } = new();
    public decimal ReleasedTotal { get; init; }
    public decimal PendingTotal { get; init; }
    public decimal OnHoldTotal { get; init; }
    public int ReceiptsSent { get; init; }
    public int ReleasedCount { get; init; }
    public List<Disbursement> NeedsReceipt { get; init; } = new();
}
