using aRevolucaoDosPet.Enums;
using aRevolucaoDosPet.Models;
using aRevolucaoDosPet.Services.Notifications;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace aRevolucaoDosPet.Services.Background;

/// <summary>Cria o lembrete APPOINTMENT_REMINDER das consultas agendadas que estão chegando.</summary>
public class AppointmentReminderJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AppointmentReminderOptions _options;
    private readonly ILogger<AppointmentReminderJob> _logger;

    public AppointmentReminderJob(
        IServiceScopeFactory scopeFactory,
        IOptions<AppointmentReminderOptions> options,
        ILogger<AppointmentReminderJob> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.IntervalMinutes));
        using var timer = new PeriodicTimer(interval);
        do
        {
            await RunCycleAsync(stoppingToken);
        }
        while (await WaitNextTickAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitNextTickAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<IMongoDatabase>();
            var publisher = scope.ServiceProvider.GetRequiredService<INotificationPublisher>();
            var appointments = database.GetCollection<Appointment>("Appointments");

            var due = await FindDueAppointmentsAsync(appointments, cancellationToken);
            foreach (var appointment in due)
            {
                await SendReminderAsync(appointments, publisher, appointment, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Falha no ciclo de lembretes de consulta.");
        }
    }

    private async Task<List<Appointment>> FindDueAppointmentsAsync(
        IMongoCollection<Appointment> appointments,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var limit = now.AddHours(_options.HoursBefore);
        return await appointments
            .Find(item => item.Status == AppointmentStatus.SCHEDULED &&
                          !item.ReminderSent &&
                          item.ScheduledAt >= now &&
                          item.ScheduledAt <= limit)
            .ToListAsync(cancellationToken);
    }

    private async Task SendReminderAsync(
        IMongoCollection<Appointment> appointments,
        INotificationPublisher publisher,
        Appointment appointment,
        CancellationToken cancellationToken)
    {
        // O filtro com reminder_sent == false garante que só uma instância envie o lembrete.
        var claimed = await appointments.UpdateOneAsync(
            item => item.Id == appointment.Id && !item.ReminderSent,
            Builders<Appointment>.Update.Set(item => item.ReminderSent, true),
            cancellationToken: cancellationToken);
        if (claimed.ModifiedCount == 0) return;

        await publisher.NotifyPetTutorsAsync(new PetNotification(
            appointment.PetId,
            ActorUserId: null,
            NotificationType.APPOINTMENT_REMINDER,
            "Lembrete de consulta",
            $"{{pet}} tem a consulta \"{appointment.Title}\" em {ToBrasilia(appointment.ScheduledAt):dd/MM/yyyy 'às' HH:mm}.",
            new Dictionary<string, string> { ["appointmentId"] = appointment.Id }), cancellationToken);
    }

    private static DateTime ToBrasilia(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), BrasiliaTimeZone());

    private static TimeZoneInfo BrasiliaTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }
}
