using aRevolucaoDosPet.Config;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});


builder.Services.AddSwaggerConfig();
builder.Services.AddMongoConfig(builder.Configuration);
builder.Services.AddCloudinaryConfig(builder.Configuration);
builder.Services.Configure<aRevolucaoDosPet.Services.Background.AppointmentReminderOptions>(
    builder.Configuration.GetSection(aRevolucaoDosPet.Services.Background.AppointmentReminderOptions.SectionName));
builder.Services.AddDependencyInjectionConfig();
builder.Services.AddJwtConfig(builder.Configuration);

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "A revolução dos pets v1");
    c.RoutePrefix = string.Empty; 
});

app.UseCors("AllowAll");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();