using aRevolucaoDosPet.DTOs;

namespace aRevolucaoDosPet.Services.Interfaces;

public interface IReportService
{
    Task<ReportResponseDto> CreateAsync(CreateReportRequest request, string? reporterUserId, CancellationToken cancellationToken = default);
    Task<PagedResult<ReportResponseDto>> SearchAsync(ReportSearchFilter filter, string? reporterUserId, CancellationToken cancellationToken = default);
    Task<ReportResponseDto?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<ReportResponseDto?> ResolveAsync(string id, ResolveReportRequest request, string? adminUserId, CancellationToken cancellationToken = default);
    Task<bool> UnhideAsync(UnhideContentRequest request, CancellationToken cancellationToken = default);
}

public sealed class ReportTargetNotFoundException : Exception;
public sealed class ReportOwnTargetException : Exception;
public sealed class ReportDuplicateException : Exception;
public sealed class ReportAlreadyResolvedException : Exception;
