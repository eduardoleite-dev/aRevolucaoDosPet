using aRevolucaoDosPet.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace aRevolucaoDosPet.Models;

// Vínculo entre um pet e um veterinário, com as permissões que o tutor concedeu.
public class PetVetLink
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonElement("pet_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string PetId { get; set; } = string.Empty;

    [BsonElement("vet_user_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string VetUserId { get; set; } = string.Empty;

    [BsonElement("requested_by_user_id")]
    [BsonRepresentation(BsonType.ObjectId)]
    public string RequestedByUserId { get; set; } = string.Empty;

    [BsonElement("status")]
    [BsonRepresentation(BsonType.String)]
    public PetVetLinkStatus Status { get; set; } = PetVetLinkStatus.PENDING;

    [BsonElement("can_view")]
    public bool CanView { get; set; }

    [BsonElement("can_write")]
    public bool CanWrite { get; set; }

    [BsonElement("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [BsonElement("responded_at")]
    public DateTime? RespondedAt { get; set; }

    [BsonElement("revoked_at")]
    public DateTime? RevokedAt { get; set; }
}
