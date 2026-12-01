using System.Text.Json;
using aRevolucaoDosPet.DTOs;
using aRevolucaoDosPet.Enums;
using aRevolucaoDosPet.Models;
using aRevolucaoDosPet.Services.Interfaces;
using MongoDB.Bson;
using MongoDB.Driver;

namespace aRevolucaoDosPet.Services;

public class ReportService : IReportService
{
    private readonly IMongoCollection<Report> _reports;
    private readonly ReportTargetStore _targets;
    private readonly INotificationService _notifications;
    private readonly ILogger<ReportService> _logger;

    public ReportService(IMongoDatabase database, INotificationService notifications, ILogger<ReportService> logger)
    {
        _reports = database.GetCollection<Report>("Reports");
        _targets = new ReportTargetStore(database);
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<ReportResponseDto> CreateAsync(CreateReportRequest request, string? reporterUserId, CancellationToken cancellationToken = default)
    {
        PetRecordHelper.EnsureObjectId(reporterUserId, "userId");
        PetRecordHelper.EnsureObjectId(request.TargetId, "targetId");

        var ownerId = await _targets.FindOwnerIdAsync(request.TargetType, request.TargetId, cancellationToken)
                      ?? throw new ReportTargetNotFoundException();
        if (ownerId == reporterUserId) throw new ReportOwnTargetException();

        var alreadyOpen = await _reports.Find(item => item.ReporterUserId == reporterUserId &&
                item.TargetType == request.TargetType && item.TargetId == request.TargetId && item.Status == ReportStatus.OPEN)
            .AnyAsync(cancellationToken);
        if (alreadyOpen) throw new ReportDuplicateException();

        var report = new Report
        {
            ReporterUserId = reporterUserId!,
            TargetType = request.TargetType,
            TargetId = request.TargetId,
            Reason = request.Reason,
            Description = PetRecordHelper.NormalizeOptional(request.Description)
        };
        await _reports.InsertOneAsync(report, cancellationToken: cancellationToken);
        return ToResponse(report, false);
    }

    public async Task<PagedResult<ReportResponseDto>> SearchAsync(ReportSearchFilter filter, string? reporterUserId, CancellationToken cancellationToken = default)
    {
        var builder = Builders<Report>.Filter;
        var filters = new List<FilterDefinition<Report>>();
        if (reporterUserId is not null) filters.Add(builder.Eq(report => report.ReporterUserId, reporterUserId));
        if (filter.Status.HasValue) filters.Add(builder.Eq(report => report.Status, filter.Status.Value));
        if (filter.TargetType.HasValue) filters.Add(builder.Eq(report => report.TargetType, filter.TargetType.Value));

        var query = filters.Count == 0 ? builder.Empty : builder.And(filters);
        var count = await _reports.CountDocumentsAsync(query, cancellationToken: cancellationToken);
        var items = await _reports.Find(query).SortByDescending(report => report.CreatedAt).ThenBy(report => report.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Limit(filter.PageSize).ToListAsync(cancellationToken);

        var result = new List<ReportResponseDto>(items.Count);
        foreach (var item in items) result.Add(await ToResponseAsync(item, cancellationToken));
        return new PagedResult<ReportResponseDto>(result, count, filter.PageNumber, filter.PageSize);
    }

    public async Task<ReportResponseDto?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var report = await _reports.Find(item => item.Id == id).FirstOrDefaultAsync(cancellationToken);
        return report is null ? null : await ToResponseAsync(report, cancellationToken);
    }

    public async Task<ReportResponseDto?> ResolveAsync(string id, ResolveReportRequest request, string? adminUserId, CancellationToken cancellationToken = default)
    {
        if (request.Status == ReportStatus.OPEN) throw new ArgumentException("A decisão deve ser UPHELD ou DISMISSED.");
        var report = await FindOpenReportAsync(id, cancellationToken);
        if (report is null) return null;
        if (request.HideContent && (request.Status != ReportStatus.UPHELD || !ReportTargetStore.CanHide(report.TargetType)))
        {
            throw new ArgumentException("Só é possível ocultar posts, comentários e pets de uma denúncia procedente.");
        }

        var related = await _reports.Find(item => item.TargetType == report.TargetType && item.TargetId == report.TargetId &&
            item.Status == ReportStatus.OPEN).ToListAsync(cancellationToken);
        await _reports.UpdateManyAsync(
            Builders<Report>.Filter.In(item => item.Id, related.Select(item => item.Id)),
            Builders<Report>.Update
                .Set(item => item.Status, request.Status)
                .Set(item => item.ResolutionNote, PetRecordHelper.NormalizeOptional(request.ResolutionNote))
                .Set(item => item.ResolvedByUserId, adminUserId)
                .Set(item => item.ResolvedAt, DateTime.UtcNow),
            cancellationToken: cancellationToken);

        if (request.HideContent)
        {
            await _targets.SetHiddenAsync(report.TargetType, report.TargetId, DateTime.UtcNow, cancellationToken);
        }

        foreach (var item in related) await NotifyReporterAsync(item, request.Status, cancellationToken);
        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task<bool> UnhideAsync(UnhideContentRequest request, CancellationToken cancellationToken = default)
    {
        PetRecordHelper.EnsureObjectId(request.TargetId, "targetId");
        return await _targets.SetHiddenAsync(request.TargetType, request.TargetId, null, cancellationToken);
    }

    private async Task<Report?> FindOpenReportAsync(string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var report = await _reports.Find(item => item.Id == id).FirstOrDefaultAsync(cancellationToken);
        if (report is null) return null;
        if (report.Status != ReportStatus.OPEN) throw new ReportAlreadyResolvedException();
        return report;
    }

    private async Task NotifyReporterAsync(Report report, ReportStatus status, CancellationToken cancellationToken)
    {
        try
        {
            var upheld = status == ReportStatus.UPHELD;
            await _notifications.CreateAsync(new CreateNotificationRequest
            {
                UserId = report.ReporterUserId,
                Type = NotificationType.REPORT_RESULT,
                Title = upheld ? "Denúncia procedente" : "Denúncia analisada",
                Body = upheld
                    ? "Analisamos sua denúncia e tomamos providências. Obrigado por ajudar a comunidade."
                    : "Analisamos sua denúncia e não encontramos violação das regras.",
                Data = new Dictionary<string, JsonElement> { ["reportId"] = JsonSerializer.SerializeToElement(report.Id) }
            }, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Falha ao notificar o resultado da denúncia {ReportId}.", report.Id);
        }
    }

    private async Task<ReportResponseDto> ToResponseAsync(Report report, CancellationToken cancellationToken) =>
        ToResponse(report, await _targets.IsHiddenAsync(report.TargetType, report.TargetId, cancellationToken));

    private static ReportResponseDto ToResponse(Report report, bool targetHidden) => new(
        report.Id,
        report.ReporterUserId,
        report.TargetType,
        report.TargetId,
        report.Reason,
        report.Description,
        report.Status,
        report.ResolutionNote,
        report.ResolvedByUserId,
        targetHidden,
        report.CreatedAt,
        report.ResolvedAt);
}
