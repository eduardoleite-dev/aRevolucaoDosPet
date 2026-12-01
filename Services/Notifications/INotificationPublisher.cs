using aRevolucaoDosPet.Enums;

namespace aRevolucaoDosPet.Services.Notifications;

/// <summary>
/// Aviso para os tutores de um pet. Title e Body aceitam os marcadores {actor} (nome de quem fez a ação)
/// e {pet} (nome do pet), substituídos na publicação.
/// </summary>
public record PetNotification(
    string PetId,
    string? ActorUserId,
    NotificationType Type,
    string Title,
    string Body,
    IReadOnlyDictionary<string, string>? Data = null);

public interface INotificationPublisher
{
    /// <summary>Notifica o dono e os co-tutores do pet, exceto quem fez a ação. Nunca lança exceção.</summary>
    /// <returns>Ids dos usuários que receberam a notificação.</returns>
    Task<IReadOnlyList<string>> NotifyPetTutorsAsync(PetNotification notification, CancellationToken cancellationToken = default);

    /// <summary>Notifica um usuário específico, exceto se for quem fez a ação. Nunca lança exceção.</summary>
    Task NotifyUserAsync(string userId, PetNotification notification, CancellationToken cancellationToken = default);
}
