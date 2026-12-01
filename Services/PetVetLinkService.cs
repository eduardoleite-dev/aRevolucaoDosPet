using System.Text.Json;
using aRevolucaoDosPet.DTOs;
using aRevolucaoDosPet.Enums;
using aRevolucaoDosPet.Models;
using aRevolucaoDosPet.Services.Interfaces;
using MongoDB.Bson;
using MongoDB.Driver;

namespace aRevolucaoDosPet.Services;

public class PetVetLinkService : IPetVetLinkService
{
    private readonly IMongoCollection<PetVetLink> _links;
    private readonly IMongoCollection<Pet> _pets;
    private readonly IMongoCollection<User> _users;
    private readonly INotificationService _notifications;

    public PetVetLinkService(IMongoDatabase database, INotificationService notifications)
    {
        _links = database.GetCollection<PetVetLink>("PetVetLinks");
        _pets = database.GetCollection<Pet>("Pets");
        _users = database.GetCollection<User>("Users");
        _notifications = notifications;
    }

    public async Task<PetVetLinkResponseDto> CreateAsync(
        CreatePetVetLinkRequest request,
        string? currentUserId,
        bool isVeterinarian,
        CancellationToken cancellationToken = default)
    {
        PetRecordHelper.EnsureObjectId(request.PetId, "petId");
        PetRecordHelper.EnsureObjectId(request.VetUserId, "vetUserId");
        PetRecordHelper.EnsureObjectId(currentUserId, "userId");
        if (!request.CanView && !request.CanWrite) throw new ArgumentException("Informe ao menos uma permissão.");

        var pet = await FindPetAsync(request.PetId, cancellationToken);
        var invitedByTutor = PetRecordHelper.CanEdit(pet, currentUserId);
        var requestedByVet = isVeterinarian && request.VetUserId == currentUserId;
        if (!invitedByTutor && !requestedByVet) throw new PetVetLinkPermissionException();

        var vet = await _users.Find(user => user.Id == request.VetUserId && user.Status == UserStatus.ACTIVE)
            .FirstOrDefaultAsync(cancellationToken);
        if (vet is null || vet.AccessLevel != AccessLevel.VETERINARIO)
        {
            throw new ArgumentException("O usuário informado não é um veterinário.");
        }

        var activeLink = await _links.Find(link =>
                link.PetId == request.PetId && link.VetUserId == request.VetUserId &&
                (link.Status == PetVetLinkStatus.PENDING || link.Status == PetVetLinkStatus.APPROVED))
            .AnyAsync(cancellationToken);
        if (activeLink) throw new PetVetLinkConflictException("Já existe um vínculo ativo ou pendente entre este pet e o veterinário.");

        var now = DateTime.UtcNow;
        var link = new PetVetLink
        {
            PetId = pet.Id,
            VetUserId = vet.Id,
            RequestedByUserId = currentUserId!,
            Status = invitedByTutor ? PetVetLinkStatus.APPROVED : PetVetLinkStatus.PENDING,
            CanView = request.CanView || request.CanWrite,
            CanWrite = request.CanWrite,
            CreatedAt = now,
            RespondedAt = invitedByTutor ? now : null
        };
        await _links.InsertOneAsync(link, cancellationToken: cancellationToken);

        if (invitedByTutor) await NotifyAsync(link.VetUserId, link, "Convite de acesso ao pet", $"Você foi convidado para acompanhar {pet.Name}.", NotificationType.VET_LINK_REQUEST, cancellationToken);
        else await NotifyTutorsAsync(pet, link, vet.Name, cancellationToken);

        return ToResponse(link, vet.Name);
    }

    public async Task<PetVetLinkResponseDto> ApproveAsync(
        string id,
        ApprovePetVetLinkRequest request,
        string? currentUserId,
        CancellationToken cancellationToken = default)
    {
        var (link, pet) = await FindTutorLinkAsync(id, currentUserId, cancellationToken);
        RequireStatus(link, PetVetLinkStatus.PENDING, "Apenas pedidos pendentes podem ser respondidos.");

        link.CanView = request.CanView ?? link.CanView;
        link.CanWrite = request.CanWrite ?? link.CanWrite;
        NormalizePermissions(link);
        link.Status = PetVetLinkStatus.APPROVED;
        link.RespondedAt = DateTime.UtcNow;
        await SaveAsync(link, cancellationToken);

        await NotifyAsync(link.VetUserId, link, "Acesso aprovado", $"O tutor aprovou seu acesso a {pet.Name}.", NotificationType.VET_LINK_RESULT, cancellationToken);
        return await ToResponseAsync(link, cancellationToken);
    }

    public async Task<PetVetLinkResponseDto> DeclineAsync(string id, string? currentUserId, CancellationToken cancellationToken = default)
    {
        var (link, pet) = await FindTutorLinkAsync(id, currentUserId, cancellationToken);
        RequireStatus(link, PetVetLinkStatus.PENDING, "Apenas pedidos pendentes podem ser respondidos.");

        link.Status = PetVetLinkStatus.DECLINED;
        link.RespondedAt = DateTime.UtcNow;
        await SaveAsync(link, cancellationToken);

        await NotifyAsync(link.VetUserId, link, "Acesso recusado", $"O tutor recusou seu pedido de acesso a {pet.Name}.", NotificationType.VET_LINK_RESULT, cancellationToken);
        return await ToResponseAsync(link, cancellationToken);
    }

    public async Task<PetVetLinkResponseDto> UpdatePermissionsAsync(
        string id,
        UpdatePetVetLinkPermissionsRequest request,
        string? currentUserId,
        CancellationToken cancellationToken = default)
    {
        var (link, _) = await FindTutorLinkAsync(id, currentUserId, cancellationToken);
        RequireStatus(link, PetVetLinkStatus.APPROVED, "Apenas vínculos aprovados têm permissões editáveis.");

        link.CanView = request.CanView;
        link.CanWrite = request.CanWrite;
        NormalizePermissions(link);
        await SaveAsync(link, cancellationToken);
        return await ToResponseAsync(link, cancellationToken);
    }

    public async Task<PetVetLinkResponseDto> RevokeAsync(string id, string? currentUserId, CancellationToken cancellationToken = default)
    {
        var link = await FindLinkAsync(id, cancellationToken);
        var pet = await FindPetAsync(link.PetId, cancellationToken);
        if (link.VetUserId != currentUserId && !PetRecordHelper.CanEdit(pet, currentUserId))
        {
            throw new PetVetLinkPermissionException();
        }

        if (link.Status is not (PetVetLinkStatus.PENDING or PetVetLinkStatus.APPROVED))
        {
            throw new PetVetLinkConflictException("O vínculo já foi encerrado.");
        }

        link.Status = PetVetLinkStatus.REVOKED;
        link.RevokedAt = DateTime.UtcNow;
        await SaveAsync(link, cancellationToken);
        return await ToResponseAsync(link, cancellationToken);
    }

    public async Task<PagedResult<PetVetLinkResponseDto>> SearchAsync(
        PetVetLinkSearchFilter filter,
        string? currentUserId,
        bool isAdministrator,
        bool isVeterinarian,
        CancellationToken cancellationToken = default)
    {
        var filters = new List<FilterDefinition<PetVetLink>>();
        var vetUserId = filter.VetUserId;
        PetRecordHelper.AddObjectId(filters, "pet_id", filter.PetId);

        if (!isAdministrator)
        {
            if (!await IsTutorOfFilteredPetAsync(filter.PetId, currentUserId, cancellationToken))
            {
                if (!isVeterinarian) throw new PetVetLinkPermissionException();
                vetUserId = currentUserId;
            }
        }

        PetRecordHelper.AddObjectId(filters, "vet_user_id", vetUserId);
        if (filter.Status.HasValue) filters.Add(Builders<PetVetLink>.Filter.Eq(link => link.Status, filter.Status.Value));

        var query = filters.Count == 0 ? Builders<PetVetLink>.Filter.Empty : Builders<PetVetLink>.Filter.And(filters);
        var totalCount = await _links.CountDocumentsAsync(query, cancellationToken: cancellationToken);
        var links = await _links.Find(query)
            .SortByDescending(link => link.CreatedAt)
            .ThenBy(link => link.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Limit(filter.PageSize)
            .ToListAsync(cancellationToken);

        var names = await LoadVetNamesAsync(links, cancellationToken);
        return new PagedResult<PetVetLinkResponseDto>(
            links.Select(link => ToResponse(link, names.GetValueOrDefault(link.VetUserId))).ToList(),
            totalCount,
            filter.PageNumber,
            filter.PageSize);
    }

    private async Task<bool> IsTutorOfFilteredPetAsync(string? petId, string? userId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(petId)) return false;
        var pet = await _pets.Find(item => item.Id == petId && item.DeletedAt == null).FirstOrDefaultAsync(cancellationToken);
        return pet is not null && PetRecordHelper.CanEdit(pet, userId);
    }

    private async Task<Pet> FindPetAsync(string petId, CancellationToken cancellationToken)
    {
        var pet = await _pets.Find(item => item.Id == petId && item.DeletedAt == null).FirstOrDefaultAsync(cancellationToken);
        return pet ?? throw new PetVetLinkPetNotFoundException();
    }

    private async Task<PetVetLink> FindLinkAsync(string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _)) throw new PetVetLinkNotFoundException();
        var link = await _links.Find(item => item.Id == id).FirstOrDefaultAsync(cancellationToken);
        return link ?? throw new PetVetLinkNotFoundException();
    }

    // Busca o vínculo e exige que o usuário seja tutor do pet.
    private async Task<(PetVetLink Link, Pet Pet)> FindTutorLinkAsync(string id, string? userId, CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(id, cancellationToken);
        var pet = await FindPetAsync(link.PetId, cancellationToken);
        if (!PetRecordHelper.CanEdit(pet, userId)) throw new PetVetLinkPermissionException();
        return (link, pet);
    }

    private static void RequireStatus(PetVetLink link, PetVetLinkStatus expected, string message)
    {
        if (link.Status != expected) throw new PetVetLinkConflictException(message);
    }

    // Escrever exige poder ver; sem nenhuma permissão o vínculo não faz sentido.
    private static void NormalizePermissions(PetVetLink link)
    {
        if (link.CanWrite) link.CanView = true;
        if (!link.CanView) throw new ArgumentException("Informe ao menos uma permissão.");
    }

    private Task SaveAsync(PetVetLink link, CancellationToken cancellationToken) =>
        _links.ReplaceOneAsync(item => item.Id == link.Id, link, cancellationToken: cancellationToken);

    private async Task NotifyTutorsAsync(Pet pet, PetVetLink link, string vetName, CancellationToken cancellationToken)
    {
        var tutorIds = pet.CoTutorIds.Select(id => id.ToString()).Prepend(pet.OwnerId);
        foreach (var tutorId in tutorIds)
        {
            await NotifyAsync(tutorId, link, "Pedido de acesso de veterinário", $"{vetName} pediu acesso aos dados de saúde de {pet.Name}.", NotificationType.VET_LINK_REQUEST, cancellationToken);
        }
    }

    // Falha ao notificar nunca quebra a operação principal.
    private async Task NotifyAsync(string userId, PetVetLink link, string title, string body, NotificationType type, CancellationToken cancellationToken)
    {
        try
        {
            await _notifications.CreateAsync(new CreateNotificationRequest
            {
                UserId = userId,
                PetId = link.PetId,
                Type = type,
                Title = title,
                Body = body,
                Data = new Dictionary<string, JsonElement>
                {
                    ["linkId"] = JsonSerializer.SerializeToElement(link.Id),
                    ["petId"] = JsonSerializer.SerializeToElement(link.PetId)
                }
            }, cancellationToken);
        }
        catch (Exception)
        {
            // Notificação é acessória.
        }
    }

    private async Task<Dictionary<string, string>> LoadVetNamesAsync(IEnumerable<PetVetLink> links, CancellationToken cancellationToken)
    {
        var ids = links.Select(link => link.VetUserId).Distinct().ToList();
        if (ids.Count == 0) return [];
        var users = await _users.Find(user => ids.Contains(user.Id)).ToListAsync(cancellationToken);
        return users.ToDictionary(user => user.Id, user => user.Name);
    }

    private async Task<PetVetLinkResponseDto> ToResponseAsync(PetVetLink link, CancellationToken cancellationToken)
    {
        var names = await LoadVetNamesAsync([link], cancellationToken);
        return ToResponse(link, names.GetValueOrDefault(link.VetUserId));
    }

    private static PetVetLinkResponseDto ToResponse(PetVetLink link, string? vetName) => new(
        link.Id,
        link.PetId,
        link.VetUserId,
        vetName,
        link.RequestedByUserId,
        link.Status,
        link.CanView,
        link.CanWrite,
        link.CreatedAt,
        link.RespondedAt,
        link.RevokedAt);
}
