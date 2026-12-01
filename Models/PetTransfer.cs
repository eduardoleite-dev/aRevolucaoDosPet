using aRevolucaoDosPet.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace aRevolucaoDosPet.Models;

public class PetTransfer
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("pet_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string PetId { get; set; } = string.Empty;

    [BsonElement("from_user_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string FromUserId { get; set; } = string.Empty;

    [BsonElement("to_user_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string ToUserId { get; set; } = string.Empty;

    [BsonElement("status")]
    [BsonRepresentation(BsonType.String)]
    public PetTransferStatus Status { get; set; } = PetTransferStatus.PENDING;

    [BsonElement("message")]
    public string? Message { get; set; }

    [BsonElement("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [BsonElement("responded_at")]
    public DateTime? RespondedAt { get; set; }
}
