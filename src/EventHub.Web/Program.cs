using EventHub.Web.Components;
using EventHub.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddScoped<AuthSession>();
builder.Services.AddHttpClient<EventHubApiClient>((services, client) =>
{
    var baseUrl = services.GetRequiredService<IConfiguration>()["EventHubApi:BaseUrl"];
    if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var apiBaseAddress))
    {
        throw new InvalidOperationException(
            "Configure EventHubApi:BaseUrl with the absolute base URL of the EventHub API.");
    }

    client.BaseAddress = apiBaseAddress;
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
