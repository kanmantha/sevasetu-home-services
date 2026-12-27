using HomeServices.Web.Components;
using HomeServices.Web.Services;
using MudBlazor.Services;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var apiBase = builder.Configuration[""Api:BaseUrl""] ?? ""https://localhost:7100"";
builder.Services.AddHttpClient(""Api"", c => c.BaseAddress = new Uri(apiBase));
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<SessionState>();

var app = builder.Build();
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(""/Error"", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute(""/not-found"", createScopeForStatusCodePages: true);
if (!string.Equals(Environment.GetEnvironmentVariable(""RENDER""), ""true"", StringComparison.OrdinalIgnoreCase))
    app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
