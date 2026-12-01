using System.ComponentModel.DataAnnotations;
using aRevolucaoDosPet.Enums;

namespace aRevolucaoDosPet.DTOs;

public class CreateReportRequest
{
    [EnumDataType(typeof(ReportTargetType))]
    public required ReportTargetType TargetType { get; init; }

    [Required]
    public string TargetId { get; set; } = string.Empty;

    [EnumDataType(typeof(ReportReason))]
    public required ReportReason Reason { get; init; }

    [StringLength(500)]
    public string? Description { get; set; }
}

public class ResolveReportRequest
{
    [EnumDataType(typeof(ReportStatus))]
    public required ReportStatus Status { get; init; }

    [StringLength(500)]
    public string? ResolutionNote { get; set; }

    public bool HideContent { get; set; }
}

public class UnhideContentRequest
{
    [EnumDataType(typeof(ReportTargetType))]
    public required ReportTargetType TargetType { get; init; }

    [Required]
    public string TargetId { get; set; } = string.Empty;
}

public class ReportSearchFilter
{
    [Range(1, 1_000_000)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    public ReportStatus? Status { get; set; }
    public ReportTargetType? TargetType { get; set; }
}

public record ReportResponseDto(
    string Id,
    string ReporterUserId,
    ReportTargetType TargetType,
    string TargetId,
    ReportReason Reason,
    string? Description,
    ReportStatus Status,
    string? ResolutionNote,
    string? ResolvedByUserId,
    bool TargetHidden,
    DateTime CreatedAt,
    DateTime? ResolvedAt
);
