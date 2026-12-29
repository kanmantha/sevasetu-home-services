using MudBlazor;

namespace HomeServices.Web.Services;

public static class StatusText
{
    public static string Label(string? status) => status switch
    {
        "Pending" => "Pending confirmation",
        "Confirmed" => "Confirmed",
        "ProfessionalAssigned" => "Professional assigned",
        "ProfessionalOnTheWay" => "On the way",
        "Arrived" => "Professional arrived",
        "JobStarted" => "In progress",
        "JobCompleted" => "Job completed",
        "PaymentCompleted" => "Payment completed",
        "Closed" => "Closed",
        "Cancelled" => "Cancelled",
        "Rejected" => "Rejected",
        "Rescheduled" => "Rescheduled",
        "RefundPending" => "Refund pending",
        "Refunded" => "Refunded",
        null or "" => "",
        _ => status
    };

    public static Color ChipColor(string? status) => status switch
    {
        "JobCompleted" or "PaymentCompleted" or "Closed" => Color.Success,
        "Cancelled" or "Rejected" or "Refunded" => Color.Error,
        "Pending" or "RefundPending" => Color.Warning,
        "ProfessionalOnTheWay" or "Arrived" or "JobStarted" => Color.Info,
        _ => Color.Primary
    };

    public static bool IsCompleted(string? status) =>
        status is "JobCompleted" or "PaymentCompleted" or "Closed";

    public static bool IsActive(string? status) =>
        status is "Confirmed" or "ProfessionalAssigned" or "ProfessionalOnTheWay" or "Arrived" or "JobStarted";

    public static (string Status, string Label)[] NextActions(string? status) => status switch
    {
        "Confirmed" or "ProfessionalAssigned" => new[] { ("ProfessionalOnTheWay", "Start journey"), ("Arrived", "Mark arrived") },
        "ProfessionalOnTheWay" => new[] { ("Arrived", "Mark arrived") },
        "Arrived" => new[] { ("JobStarted", "Start job") },
        "JobStarted" => new[] { ("JobCompleted", "Complete job") },
        _ => Array.Empty<(string, string)>()
    };

    public static string DocStatusLabel(string? status) => status switch
    {
        "Approved" => "Approved",
        "Submitted" => "Under review",
        "Rejected" => "Rejected",
        _ => "Pending"
    };

    public static Color DocStatusColor(string? status) => status switch
    {
        "Approved" => Color.Success,
        "Rejected" => Color.Error,
        "Submitted" => Color.Warning,
        _ => Color.Default
    };
}
