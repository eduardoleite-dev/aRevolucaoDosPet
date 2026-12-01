using aRevolucaoDosPet.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace aRevolucaoDosPet.Models;

public class Report
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("reporter_user_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string ReporterUserId { get; set; } = string.Empty;

    [BsonElement("target_type")]
    [BsonRepresentation(BsonType.String)]
    public ReportTargetType TargetType { get; set; }

    [BsonElement("target_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string TargetId { get; set; } = string.Empty;

    [BsonElement("reason")]
    [BsonRepresentation(BsonType.String)]
    public ReportReason Reason { get; set; }

    [BsonElement("description")]
    public string? Description { get; set; }

    [BsonElement("status")]
    [BsonRepresentation(BsonType.String)]
    public ReportStatus Status { get; set; } = ReportStatus.OPEN;

    [BsonElement("resolution_note")]
    public string? ResolutionNote { get; set; }

    [BsonElement("resolved_by_user_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? ResolvedByUserId { get; set; }

    [BsonElement("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [BsonElement("resolved_at")]
    public DateTime? ResolvedAt { get; set; }
}
