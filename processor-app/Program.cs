using ProcessorApp;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<ProcessorState>();
builder.Services.AddHostedService<MigrationBackgroundService>();

var app = builder.Build();

var podName = Environment.GetEnvironmentVariable("HOSTNAME") ?? "unknown";

app.MapGet("/status", (ProcessorState state) =>
    Results.Ok(new
    {
        podName,
        status = state.Status == ProcessorStatus.Running ? "running" : "stopped"
    }));

app.MapPost("/stop", (ProcessorState state) =>
{
    state.Stop();
    return Results.Ok();
});

app.MapPost("/start", (ProcessorState state) =>
{
    state.Start();
    return Results.Ok();
});

app.Run("http://+:8081");
