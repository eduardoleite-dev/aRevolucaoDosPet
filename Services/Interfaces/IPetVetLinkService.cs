using aRevolucaoDosPet.DTOs;

namespace aRevolucaoDosPet.Services.Interfaces;

public interface IPetVetLinkService
{
    Task<PetVetLinkResponseDto> CreateAsync(CreatePetVetLinkRequest request, string? currentUserId, bool isVeterinarian, CancellationToken cancellationToken = default);
    Task<PetVetLinkResponseDto> ApproveAsync(string id, ApprovePetVetLinkRequest request, string? currentUserId, CancellationToken cancellationToken = default);
    Task<PetVetLinkResponseDto> DeclineAsync(string id, string? currentUserId, CancellationToken cancellationToken = default);
    Task<PetVetLinkResponseDto> UpdatePermissionsAsync(string id, UpdatePetVetLinkPermissionsRequest request, string? currentUserId, CancellationToken cancellationToken = default);
    Task<PetVetLinkResponseDto> RevokeAsync(string id, string? currentUserId, CancellationToken cancellationToken = default);
    Task<PagedResult<PetVetLinkResponseDto>> SearchAsync(PetVetLinkSearchFilter filter, string? currentUserId, bool isAdministrator, bool isVeterinarian, CancellationToken cancellationToken = default);
}

public sealed class PetVetLinkNotFoundException : Exception;
public sealed class PetVetLinkPetNotFoundException : Exception;
public sealed class PetVetLinkPermissionException : Exception;
public sealed class PetVetLinkConflictException(string message) : Exception(message);
