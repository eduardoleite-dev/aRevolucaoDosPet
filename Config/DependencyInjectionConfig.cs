using aRevolucaoDosPet.Services;
using aRevolucaoDosPet.Services.Interfaces;
using aRevolucaoDosPet.Services.Background;
using aRevolucaoDosPet.Services.Notifications;

namespace aRevolucaoDosPet.Config;

public static class DependencyInjectionConfig
{
    public static IServiceCollection AddDependencyInjectionConfig(this IServiceCollection services)
    {
        services.AddScoped<IMongoTestService, MongoTestService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IUserSettingsService, UserSettingsService>();
        services.AddScoped<IPetService, PetService>();
        services.AddScoped<IPetFollowerService, PetFollowerService>();
        services.AddScoped<IPostService, PostService>();
        services.AddScoped<IPostReactionService, PostReactionService>();
        services.AddScoped<ICommentService, CommentService>();
        services.AddScoped<IStoryService, StoryService>();
        services.AddScoped<IVaccineService, VaccineService>();
        services.AddScoped<IAppointmentService, AppointmentService>();
        services.AddScoped<IWeightLogService, WeightLogService>();
        services.AddScoped<IDiaryEntryService, DiaryEntryService>();
        services.AddScoped<IExpenseService, ExpenseService>();
        services.AddScoped<IHeatCycleService, HeatCycleService>();
        services.AddScoped<IPregnancyService, PregnancyService>();
        services.AddScoped<IWalkService, WalkService>();
        services.AddScoped<IWalkEncounterService, WalkEncounterService>();
        services.AddScoped<IPlaceService, PlaceService>();
        services.AddScoped<IPlaceReviewService, PlaceReviewService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<INotificationPublisher, NotificationPublisher>();
        services.AddHostedService<AppointmentReminderJob>();
        services.AddScoped<IPetTransferService, PetTransferService>();
        services.AddScoped<IPetVetLinkService, PetVetLinkService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddHostedService<MongoIndexInitializer>();
        return services;
    }
}