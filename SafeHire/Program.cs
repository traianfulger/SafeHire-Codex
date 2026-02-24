using Microsoft.AspNetCore.HttpLogging;
using SafeHire.Components;
using SafeHire.Core.Options;
using SafeHire.Core.Services;
using SafeHire.Core.State;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "yyyy-MM-dd HH:mm:ss ";
});
builder.Logging.SetMinimumLevel(LogLevel.Information);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields = HttpLoggingFields.RequestMethod |
                            HttpLoggingFields.RequestPath |
                            HttpLoggingFields.RequestQuery |
                            HttpLoggingFields.ResponseStatusCode |
                            HttpLoggingFields.Duration;
});
builder.Services.AddHttpClient();
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection(GeminiOptions.SectionName));
builder.Services.AddSingleton<ThoughtStream>();
builder.Services.AddSingleton<ResumeContextStore>();
builder.Services.AddSingleton<ITextExtractionService, TextExtractionService>();
builder.Services.AddSingleton<IPrivacyService, PrivacyService>();
builder.Services.AddSingleton<IAuditOrchestrator, AuditOrchestrator>();
builder.Services.AddSingleton<IReportService, ReportService>();
builder.Services.AddSingleton<ILlmTraceLogger, LlmTraceLogger>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseAntiforgery();
app.UseHttpLogging();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapGet("/health", () => Results.Ok(new { status = "ok", app = "SafeHire" }));

if (app.Urls.Count == 0)
{
    app.Urls.Add("http://127.0.0.1:5123");
}

app.Logger.LogInformation("SafeHire booting. URLs: {Urls}", string.Join(", ", app.Urls));

app.Run();
