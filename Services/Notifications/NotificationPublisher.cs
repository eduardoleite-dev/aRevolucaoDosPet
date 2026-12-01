using System.Text.Json;
using aRevolucaoDosPet.DTOs;
using aRevolucaoDosPet.Enums;
using aRevolucaoDosPet.Models;
using aRevolucaoDosPet.Services.Interfaces;
using MongoDB.Driver;

namespace aRevolucaoDosPet.Services.Notifications;

public class NotificationPublisher : INotificationPublisher
{
    private readonly INotificationService _notifications;
    private readonly IMongoCollection<Pet> _pets;
    private readonly IMongoCollection<User> _users;
    private readonly IMongoCollection<UserSettings> _settings;
    private readonly ILogger<NotificationPublisher> _logger;

    public NotificationPublisher(
        IMongoDatabase database,
        INotificationService notifications,
        ILogger<NotificationPublisher> logger)
    {
        _pets = database.GetCollection<Pet>("Pets");
        _users = database.GetCollection<User>("Users");
        _settings = database.GetCollection<UserSettings>("UserSettings");
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<IReadOnlyList<string>> NotifyPetTutorsAsync(
        PetNotification notification,
        CancellationToken cancellationToken = default)
    {
        var notified = new List<string>();
        try
        {
            var pet = await _pets.Find(item => item.Id == notification.PetId && item.DeletedAt == null)
                .FirstOrDefaultAsync(cancellationToken);
            if (pet is null) return notified;

            var message = await BuildMessageAsync(pet, notification, cancellationToken);
            foreach (var tutorId in GetTutorIds(pet).Where(id => id != notification.ActorUserId))
            {
                if (await TrySendAsync(tutorId, notification, message, cancellationToken)) notified.Add(tutorId);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Falha ao notificar os tutores do pet {PetId}.", notification.PetId);
        }

        return notified;
    }

    public async Task NotifyUserAsync(
        string userId,
        PetNotification notification,
        CancellationToken cancellationToken = default)
    {
        if (userId == notification.ActorUserId) return;
        try
        {
            var pet = await _pets.Find(item => item.Id == notification.PetId && item.DeletedAt == null)
                .FirstOrDefaultAsync(cancellationToken);
            if (pet is null) return;

            var message = await BuildMessageAsync(pet, notification, cancellationToken);
            await TrySendAsync(userId, notification, message, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Falha ao notificar o usuário {UserId}.", userId);
        }
    }

    private static IEnumerable<string> GetTutorIds(Pet pet) =>
        pet.CoTutorIds.Select(id => id.ToString()).Prepend(pet.OwnerId).Distinct();

    private async Task<(string Title, string Body)> BuildMessageAsync(
        Pet pet,
        PetNotification notification,
        CancellationToken cancellationToken)
    {
        var actorName = await GetActorNameAsync(notification.ActorUserId, cancellationToken);
        string Fill(string text) => text.Replace("{actor}", actorName).Replace("{pet}", pet.Name);
        return (Fill(notification.Title), Fill(notification.Body));
    }

    private async Task<string> GetActorNameAsync(string? actorUserId, CancellationToken cancellationToken)
    {
        if (actorUserId is null) return "Alguém";
        var name = await _users.Find(user => user.Id == actorUserId)
            .Project(user => user.Name)
            .FirstOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(name) ? "Alguém" : name;
    }

    private async Task<bool> TrySendAsync(
        string userId,
        PetNotification notification,
        (string Title, string Body) message,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await WantsNotificationAsync(userId, notification.Type, cancellationToken)) return false;

            await _notifications.CreateAsync(new CreateNotificationRequest
            {
                UserId = userId,
                PetId = notification.PetId,
                Type = notification.Type,
                Title = message.Title,
                Body = message.Body,
                Data = ToData(notification)
            }, cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Falha ao criar a notificação {Type} para o usuário {UserId}.", notification.Type, userId);
            return false;
        }
    }

    /// <summary>Sem configurações salvas, o usuário recebe tudo; com elas, vale a preferência do tipo.</summary>
    private async Task<bool> WantsNotificationAsync(string userId, NotificationType type, CancellationToken cancellationToken)
    {
        var settings = await _settings.Find(item => item.UserId == userId).FirstOrDefaultAsync(cancellationToken);
        if (settings is null) return true;

        var preferences = settings.Notifications;
        return type switch
        {
            NotificationType.NEW_FOLLOWER => preferences.Followers,
            NotificationType.NEW_LIKE => preferences.Likes,
            NotificationType.NEW_COMMENT => preferences.Comments,
            NotificationType.APPOINTMENT_REMINDER => preferences.Appointment,
            _ => true
        };
    }

    /// <summary>Data sempre leva o petId, além das chaves da origem (postId, commentId, appointmentId...).</summary>
    private static Dictionary<string, JsonElement> ToData(PetNotification notification)
    {
        var values = new Dictionary<string, string> { ["petId"] = notification.PetId };
        foreach (var (key, value) in notification.Data ?? new Dictionary<string, string>()) values[key] = value;
        return values.ToDictionary(item => item.Key, item => JsonSerializer.SerializeToElement(item.Value));
    }
}
