using System.ComponentModel.DataAnnotations;
using aRevolucaoDosPet.Enums;

namespace aRevolucaoDosPet.DTOs;

public class CreatePetTransferRequest
{
    [Required]
    public string PetId { get; set; } = string.Empty;

    [Required]
    public string ToUserId { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Message { get; set; }
}

public class PetTransferSearchFilter
{
    [Range(1, 1_000_000)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    // "incoming" (recebidas) ou "outgoing" (enviadas).
    public string Direction { get; set; } = "incoming";

    public PetTransferStatus? Status { get; set; }
}

public record PetTransferResponseDto(
    string Id,
    string PetId,
    string? PetName,
    string FromUserId,
    string? FromUserName,
    string ToUserId,
    string? ToUserName,
    PetTransferStatus Status,
    string? Message,
    DateTime CreatedAt,
    DateTime? RespondedAt
);
