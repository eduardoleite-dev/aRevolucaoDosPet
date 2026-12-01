using aRevolucaoDosPet.DTOs;
using aRevolucaoDosPet.Enums;
using aRevolucaoDosPet.Models;
using aRevolucaoDosPet.Services.Interfaces;
using MongoDB.Bson;
using MongoDB.Driver;

namespace aRevolucaoDosPet.Services;

public class PetTransferService : IPetTransferService
{
    private readonly IMongoCollection<PetTransfer> _transfers;
    private readonly IMongoCollection<Pet> _pets;
    private readonly IMongoCollection<User> _users;
    private readonly INotificationService _notifications;
    private readonly ILogger<PetTransferService> _logger;

    public PetTransferService(IMongoDatabase database, INotificationService notifications, ILogger<PetTransferService> logger)
    {
        _transfers = database.GetCollection<PetTransfer>("PetTransfers");
        _pets = database.GetCollection<Pet>("Pets");
        _users = database.GetCollection<User>("Users");
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<PetTransferResponseDto> CreateAsync(
        CreatePetTransferRequest request,
        string? currentUserId,
        CancellationToken cancellationToken = default)
    {
        PetRecordHelper.EnsureObjectId(currentUserId, "userId");
        PetRecordHelper.EnsureObjectId(request.PetId, "petId");
        PetRecordHelper.EnsureObjectId(request.ToUserId, "toUserId");
        if (request.ToUserId == currentUserId) throw new ArgumentException("Você não pode transferir um pet para si mesmo.");

        var pet = await _pets.Find(item => item.Id == request.PetId && item.DeletedAt == null).FirstOrDefaultAsync(cancellationToken);
        if (pet is null) throw new PetNotFoundException();
        if (pet.OwnerId != currentUserId) throw new PetTransferPermissionException();

        var target = await _users.Find(user => user.Id == request.ToUserId && user.Status == UserStatus.ACTIVE)
            .FirstOrDefaultAsync(cancellationToken);
        if (target is null) throw new PetTransferTargetNotFoundException();

        var hasPending = await _transfers.Find(item => item.PetId == pet.Id && item.Status == PetTransferStatus.PENDING)
            .AnyAsync(cancellationToken);
        if (hasPending) throw new PetTransferPendingExistsException();

        var transfer = new PetTransfer
        {
            PetId = pet.Id,
            FromUserId = currentUserId!,
            ToUserId = target.Id,
            Message = PetRecordHelper.NormalizeOptional(request.Message),
            CreatedAt = DateTime.UtcNow
        };
        await _transfers.InsertOneAsync(transfer, cancellationToken: cancellationToken);

        await NotifyAsync(transfer, transfer.ToUserId, NotificationType.PET_TRANSFER_REQUEST,
            "Pedido de transferência de pet", $"Você recebeu um pedido para se tornar tutor de {pet.Name}.", cancellationToken);
        return (await ToResponsesAsync([transfer], cancellationToken))[0];
    }

    public async Task<PagedResult<PetTransferResponseDto>> SearchAsync(
        PetTransferSearchFilter filter,
        string? currentUserId,
        CancellationToken cancellationToken = default)
    {
        PetRecordHelper.EnsureObjectId(currentUserId, "userId");
        var builder = Builders<PetTransfer>.Filter;
        var direction = filter.Direction?.Trim().ToLowerInvariant();
        var query = direction switch
        {
            "incoming" => builder.Eq(item => item.ToUserId, currentUserId),
            "outgoing" => builder.Eq(item => item.FromUserId, currentUserId),
            _ => throw new ArgumentException("A direção deve ser 'incoming' ou 'outgoing'.")
        };
        if (filter.Status.HasValue) query &= builder.Eq(item => item.Status, filter.Status.Value);

        var skip = (filter.PageNumber - 1) * filter.PageSize;
        var count = await _transfers.CountDocumentsAsync(query, cancellationToken: cancellationToken);
        var items = await _transfers.Find(query).SortByDescending(item => item.CreatedAt).ThenBy(item => item.Id)
            .Skip(skip).Limit(filter.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<PetTransferResponseDto>(
            await ToResponsesAsync(items, cancellationToken), count, filter.PageNumber, filter.PageSize);
    }

    public async Task<IReadOnlyList<PetTransferResponseDto>> GetPetHistoryAsync(
        string petId,
        string? currentUserId,
        CancellationToken cancellationToken = default)
    {
        PetRecordHelper.EnsureObjectId(petId, "petId");
        var pet = await _pets.Find(item => item.Id == petId && item.DeletedAt == null).FirstOrDefaultAsync(cancellationToken);
        if (pet is null) throw new PetNotFoundException();
        if (!PetRecordHelper.CanEdit(pet, currentUserId)) throw new PetTransferPermissionException();

        var items = await _transfers.Find(item => item.PetId == petId).SortByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return await ToResponsesAsync(items, cancellationToken);
    }

    public async Task<PetTransferResponseDto?> AcceptAsync(string id, string? currentUserId, CancellationToken cancellationToken = default)
    {
        var transfer = await FindForResponderAsync(id, t => t.ToUserId, currentUserId, cancellationToken);
        if (transfer is null) return null;

        var transferred = await TransferOwnershipAsync(transfer, cancellationToken);
        if (!transferred) throw new PetTransferNotPendingException();

        var updated = await RespondAsync(transfer, PetTransferStatus.ACCEPTED, cancellationToken)
                      ?? throw new PetTransferNotPendingException();
        await NotifyResultAsync(updated, "aceitou", cancellationToken);
        return (await ToResponsesAsync([updated], cancellationToken))[0];
    }

    public async Task<PetTransferResponseDto?> DeclineAsync(string id, string? currentUserId, CancellationToken cancellationToken = default)
    {
        var transfer = await FindForResponderAsync(id, t => t.ToUserId, currentUserId, cancellationToken);
        if (transfer is null) return null;

        var updated = await RespondAsync(transfer, PetTransferStatus.DECLINED, cancellationToken)
                      ?? throw new PetTransferNotPendingException();
        await NotifyResultAsync(updated, "recusou", cancellationToken);
        return (await ToResponsesAsync([updated], cancellationToken))[0];
    }

    public async Task<PetTransferResponseDto?> CancelAsync(string id, string? currentUserId, CancellationToken cancellationToken = default)
    {
        var transfer = await FindForResponderAsync(id, t => t.FromUserId, currentUserId, cancellationToken);
        if (transfer is null) return null;

        var updated = await RespondAsync(transfer, PetTransferStatus.CANCELED, cancellationToken)
                      ?? throw new PetTransferNotPendingException();
        return (await ToResponsesAsync([updated], cancellationToken))[0];
    }

    // Busca a transferência pendente e confere se o usuário é a parte autorizada (destinatário ou remetente).
    private async Task<PetTransfer?> FindForResponderAsync(
        string id,
        Func<PetTransfer, string> authorizedUser,
        string? currentUserId,
        CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var transfer = await _transfers.Find(item => item.Id == id).FirstOrDefaultAsync(cancellationToken);
        if (transfer is null) return null;
        if (authorizedUser(transfer) != currentUserId) throw new PetTransferPermissionException();
        if (transfer.Status != PetTransferStatus.PENDING) throw new PetTransferNotPendingException();
        return transfer;
    }

    // Update atômico: só troca o dono se o pet ainda pertence ao remetente.
    private async Task<bool> TransferOwnershipAsync(PetTransfer transfer, CancellationToken cancellationToken)
    {
        var update = Builders<Pet>.Update
            .Set(pet => pet.OwnerId, transfer.ToUserId)
            .Pull(pet => pet.CoTutorIds, ObjectId.Parse(transfer.ToUserId))
            .Set(pet => pet.UpdatedAt, DateTime.UtcNow);
        var result = await _pets.UpdateOneAsync(
            pet => pet.Id == transfer.PetId && pet.OwnerId == transfer.FromUserId && pet.DeletedAt == null,
            update,
            cancellationToken: cancellationToken);
        return result.ModifiedCount == 1;
    }

    // Marca a resposta somente se ainda estiver pendente (evita respostas concorrentes).
    private Task<PetTransfer?> RespondAsync(PetTransfer transfer, PetTransferStatus status, CancellationToken cancellationToken) =>
        _transfers.FindOneAndUpdateAsync<PetTransfer>(
            item => item.Id == transfer.Id && item.Status == PetTransferStatus.PENDING,
            Builders<PetTransfer>.Update
                .Set(item => item.Status, status)
                .Set(item => item.RespondedAt, DateTime.UtcNow),
            new FindOneAndUpdateOptions<PetTransfer> { ReturnDocument = ReturnDocument.After },
            cancellationToken)!;

    private async Task NotifyResultAsync(PetTransfer transfer, string verb, CancellationToken cancellationToken)
    {
        var petName = await _pets.Find(pet => pet.Id == transfer.PetId).Project(pet => pet.Name).FirstOrDefaultAsync(cancellationToken);
        await NotifyAsync(transfer, transfer.FromUserId, NotificationType.PET_TRANSFER_RESULT,
            "Resposta da transferência de pet", $"O destinatário {verb} a transferência de {petName}.", cancellationToken);
    }

    // Falha ao notificar nunca quebra a operação principal.
    private async Task NotifyAsync(
        PetTransfer transfer,
        string userId,
        NotificationType type,
        string title,
        string body,
        CancellationToken cancellationToken)
    {
        try
        {
            await _notifications.CreateAsync(new CreateNotificationRequest
            {
                UserId = userId,
                PetId = transfer.PetId,
                Type = type,
                Title = title,
                Body = body,
                Data = new Dictionary<string, System.Text.Json.JsonElement>
                {
                    ["transferId"] = ToJson(transfer.Id),
                    ["petId"] = ToJson(transfer.PetId)
                }
            }, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Falha ao notificar sobre a transferência {TransferId}.", transfer.Id);
        }
    }

    private static System.Text.Json.JsonElement ToJson(string value) =>
        System.Text.Json.JsonSerializer.SerializeToElement(value);

    private async Task<IReadOnlyList<PetTransferResponseDto>> ToResponsesAsync(
        IReadOnlyCollection<PetTransfer> transfers,
        CancellationToken cancellationToken)
    {
        var petIds = transfers.Select(item => item.PetId).Distinct().ToList();
        var userIds = transfers.SelectMany(item => new[] { item.FromUserId, item.ToUserId }).Distinct().ToList();
        var petNames = (await _pets.Find(pet => petIds.Contains(pet.Id)).Project(pet => new { pet.Id, pet.Name })
            .ToListAsync(cancellationToken)).ToDictionary(pet => pet.Id, pet => pet.Name);
        var userNames = (await _users.Find(user => userIds.Contains(user.Id)).Project(user => new { user.Id, user.Name })
            .ToListAsync(cancellationToken)).ToDictionary(user => user.Id, user => user.Name);

        return transfers.Select(item => new PetTransferResponseDto(
            item.Id,
            item.PetId,
            petNames.GetValueOrDefault(item.PetId),
            item.FromUserId,
            userNames.GetValueOrDefault(item.FromUserId),
            item.ToUserId,
            userNames.GetValueOrDefault(item.ToUserId),
            item.Status,
            item.Message,
            item.CreatedAt,
            item.RespondedAt)).ToList();
    }
}
