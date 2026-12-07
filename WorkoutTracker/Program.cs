using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using WorkoutTracker;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Tracker")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Tracker.");
builder.Services.AddDbContext<TrackerDb>(options => options.UseSqlite(connectionString));
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Трекер тренировок",
        Version = "v1",
        Description = "Локальное приложение для учёта личных тренировок. Даты: YYYY-MM-DD."
    });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "WorkoutTracker.xml"));
});

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<TrackerDb>().Database.EnsureCreatedAsync();

app.UseSwagger();
app.UseSwaggerUI();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.Run();
