using System.Text.Json.Serialization;
using EventDrivenNotificationSystem.Contracts;
using Submission.Api.Endpoints;
using Submission.Api.Services;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5200");
builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<ISubmissionService, SubmissionService>();
builder.Services.AddSingleton<RabbitMqGradingJobPublisher>();
builder.Services.AddSingleton<IGradingJobPublisher>(provider =>
    provider.GetRequiredService<RabbitMqGradingJobPublisher>());
builder.Services.AddHostedService(provider =>
    provider.GetRequiredService<RabbitMqGradingJobPublisher>());

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/", () => Results.Ok(new { Mssv = StudentInfo.Mssv, Service = "Submission.Api" }))
    .WithSummary("Submission API health")
    .WithDescription("Confirms that Submission.Api is running.");
app.MapSubmissionEndpoints();
app.Run();
