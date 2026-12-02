using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace Iats.IntegrationTests;

public class AssetsEndToEndTests : IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _factory.InitializeAsync();
        _client = _factory.CreateClient(new() { AllowAutoRedirect = false });
    }

    public async Task DisposeAsync() => await ((IAsyncLifetime)_factory).DisposeAsync();

    [Fact]
    public async Task HealthCheck_ReturnsHealthy()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [Fact]
    public async Task GetAssets_WhenNotAuthenticated_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/v1/assets");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Location!.ToString().Should().Contain("/Account/Login");
    }

    [Fact]
    public async Task RegisterLoginAndCreateAsset_FullFlow_Succeeds()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        await RegisterAsync(email, password);
        await LoginAsync(email, password);

        var createResponse = await _client.PostAsJsonAsync("/api/v1/assets", new { name = "Widget", description = "An end-to-end test widget" });
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var getResponse = await _client.GetAsync("/api/v1/assets");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var assets = await getResponse.Content.ReadFromJsonAsync<List<AssetDtoShape>>();
        assets.Should().ContainSingle(i => i.Name == "Widget");
    }

    [Fact]
    public async Task DeleteAsset_AsNonAdminUser_IsForbidden()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        await RegisterAsync(email, password);
        await LoginAsync(email, password);

        var createResponse = await _client.PostAsJsonAsync("/api/v1/assets", new { name = "Gadget", description = (string?)null });
        var created = await createResponse.Content.ReadFromJsonAsync<AssetDtoShape>();

        var deleteResponse = await _client.DeleteAsync($"/api/v1/assets/{created!.Id}");

        deleteResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        deleteResponse.Headers.Location!.ToString().Should().Contain("/Account/AccessDenied");
    }

    private async Task RegisterAsync(string email, string password)
    {
        var token = await _client.GetAntiforgeryTokenAsync("/Account/Register");

        var response = await _client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token,
        }));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }

    private async Task LoginAsync(string email, string password)
    {
        var token = await _client.GetAntiforgeryTokenAsync("/Account/Login");

        var response = await _client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token,
        }));

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }

    private sealed record AssetDtoShape(Guid Id, string Name, string? Description, bool IsActive);
}
