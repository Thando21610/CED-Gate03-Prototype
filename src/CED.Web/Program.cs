using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using CED.Web.Services;
using Microsoft.AspNetCore.HttpOverrides;
using CED.Web.Components;
using CED.Web.Client.Services;

var builder = WebApplication.CreateBuilder(args);

var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5291/";
if (!Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out var apiBaseUri))
{
    throw new InvalidOperationException("Configure ApiBaseUrl with a valid absolute CED API address.");
}

builder.Services.AddHttpClient("CED.Api", client =>
    client.BaseAddress = apiBaseUri);
builder.Services.AddScoped<ProtectedSessionStorage>();
builder.Services.AddScoped<CedSessionStore>();
builder.Services.AddScoped<ICedSessionStore>(sp => sp.GetRequiredService<CedSessionStore>());
builder.Services.AddScoped(sp => new CedApiClient(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("CED.Api")));

// Add services to the container.
var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    Directory.CreateDirectory(dataProtectionKeysPath);
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
}

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Respect the HTTPS scheme forwarded by the managed Railway/IIS reverse proxy.
app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(CED.Web.Client.Pages.Home).Assembly);

app.Run();
