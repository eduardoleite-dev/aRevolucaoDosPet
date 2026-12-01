namespace aRevolucaoDosPet.Services.Background;

public class AppointmentReminderOptions
{
    public const string SectionName = "AppointmentReminders";

    /// <summary>Intervalo entre as execuções do job.</summary>
    public int IntervalMinutes { get; set; } = 60;

    /// <summary>Antecedência da consulta para enviar o lembrete.</summary>
    public int HoursBefore { get; set; } = 24;
}
