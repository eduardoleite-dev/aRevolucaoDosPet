using System.ComponentModel.DataAnnotations;
using aRevolucaoDosPet.Enums;

namespace aRevolucaoDosPet.DTOs;

public class CreatePetVetLinkRequest
{
    [Required]
    public string PetId { get; set; } = string.Empty;

    [Required]
    public string VetUserId { get; set; } = string.Empty;

    public bool CanView { get; set; } = true;
    public bool CanWrite { get; set; }
}

public class ApprovePetVetLinkRequest
{
    public bool? CanView { get; set; }
    public bool? CanWrite { get; set; }
}

public class UpdatePetVetLinkPermissionsRequest
{
    public bool CanView { get; set; }
    public bool CanWrite { get; set; }
}

public class PetVetLinkSearchFilter
{
    [Range(1, 1_000_000)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    public string? PetId { get; set; }
    public string? VetUserId { get; set; }
    public PetVetLinkStatus? Status { get; set; }
}

public record PetVetLinkResponseDto(
    string Id,
    string PetId,
    string VetUserId,
    string? VetName,
    string RequestedByUserId,
    PetVetLinkStatus Status,
    bool CanView,
    bool CanWrite,
    DateTime CreatedAt,
    DateTime? RespondedAt,
    DateTime? RevokedAt
);
