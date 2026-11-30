using AspireNext.Auditor;
using AspireNext.Auditor.Providers;
using AspireNext.Server.Data;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<AppDbContext>("catalogdb");

builder.Services.Configure<AuditOptions>(builder.Configuration.GetSection("Audit"));
builder.Services.Configure<SerpApiOptions>(builder.Configuration.GetSection("SerpApi"));

builder.Services.AddHttpClient<IReverseImageSearchProvider, SerpApiLensProvider>(c => c.Timeout = TimeSpan.FromSeconds(60));
builder.Services.AddHttpClient(AuditService.CandidateClient, c =>
{
    c.Timeout = TimeSpan.FromSeconds(20);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; AspireNextAuditor/1.0)");
});
builder.Services.AddScoped<AuditService>();
builder.Services.AddHostedService<AuditWorker>();

builder.Build().Run();
