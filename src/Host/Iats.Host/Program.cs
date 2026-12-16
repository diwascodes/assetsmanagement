using Iats.Host.ModuleRegistration;
using Iats.Host.Services;
using Iats.Infrastructure.Common.Authorization;
using Iats.Infrastructure.Common.Caching;
using Iats.Infrastructure.Common.ErrorHandling;
using Iats.Infrastructure.Common.HealthChecks;
using Iats.Infrastructure.Common.Logging;
using Iats.Infrastructure.Common.Middleware;
using Iats.Infrastructure.Common.Modules;
using Iats.Infrastructure.Common.Versioning;
using Iats.Modules.Identity.Application;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.UseAppSerilog();

builder.Services.AddAppProblemDetails();
builder.Services.AddAppApiVersioning();
builder.Services.AddAppHealthChecks(builder.Configuration);
builder.Services.AddAppCaching();
builder.Services.AddAuthorizationInfrastructure();
builder.Services.AddOpenApi("v1");

builder.Services
    .AddControllersWithViews()
    .AddApplicationPart(typeof(Iats.Modules.Assets.Api.AssemblyMarker).Assembly)
    .AddApplicationPart(typeof(Iats.Modules.Identity.Api.AssemblyMarker).Assembly)
    .AddApplicationPart(typeof(Iats.Modules.Reporting.Api.AssemblyMarker).Assembly)
    .AddApplicationPart(typeof(Iats.Modules.Notifications.Api.AssemblyMarker).Assembly)
    .AddApplicationPart(typeof(Iats.Modules.Configuration.Api.AssemblyMarker).Assembly)
    .AddApplicationPart(typeof(Iats.Modules.Wab.Api.AssemblyMarker).Assembly);

IModuleRegistrar[] modules =
[
    new AssetsModuleRegistrar(),
    new IdentityModuleRegistrar(),
    new ReportingModuleRegistrar(),
    new ConfigurationModuleRegistrar(),
    new WabModuleRegistrar(),
];

foreach (var module in modules)
    module.AddModule(builder.Services, builder.Configuration);

builder.Services.AddScoped<IWabMenuDefinitionProvider, WabMenuDefinitionProvider>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseCorrelationId();
app.UseSerilogRequestLogging();

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapOpenApi();

app.MapAppHealthChecks();

app.Run();

public partial class Program;
