using aRevolucaoDosPet.DTOs;

namespace aRevolucaoDosPet.Services.Interfaces;

public interface IPetTransferService
{
    Task<PetTransferResponseDto> CreateAsync(CreatePetTransferRequest request, string? currentUserId, CancellationToken cancellationToken = default);

    Task<PagedResult<PetTransferResponseDto>> SearchAsync(PetTransferSearchFilter filter, string? currentUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PetTransferResponseDto>> GetPetHistoryAsync(string petId, string? currentUserId, CancellationToken cancellationToken = default);

    Task<PetTransferResponseDto?> AcceptAsync(string id, string? currentUserId, CancellationToken cancellationToken = default);

    Task<PetTransferResponseDto?> DeclineAsync(string id, string? currentUserId, CancellationToken cancellationToken = default);

    Task<PetTransferResponseDto?> CancelAsync(string id, string? currentUserId, CancellationToken cancellationToken = default);
}

public sealed class PetTransferNotFoundException : Exception;
public sealed class PetTransferPermissionException : Exception;
public sealed class PetTransferPendingExistsException : Exception;
public sealed class PetTransferTargetNotFoundException : Exception;
// A transferência não está mais pendente ou o pet mudou de dono.
public sealed class PetTransferNotPendingException : Exception;
