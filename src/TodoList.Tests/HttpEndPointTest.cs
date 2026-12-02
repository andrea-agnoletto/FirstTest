using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using TodoList.Api.Models;
using TodoList.Api.Services;

namespace TodoList.Tests;

/// <summary>
/// Tests the TODO HTTP endpoints using an in-memory test server and isolated JSON storage.
/// </summary>
[TestFixture]
public class HttpEndPointTest
{
    private string _directory = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    /// <summary>
    /// Creates an isolated test server, store, and HTTP client.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "TodoList.HttpTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        var environment = new TestEnvironment { ContentRootPath = _directory };
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ITodoStore>();
                services.AddSingleton<ITodoStore>(new JsonTodoStore(environment));
                services.RemoveAll<IAuthenticationService>();
                services.AddSingleton<IAuthenticationService>(new JsonAuthenticationService(environment));
            }));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
    }

    /// <summary>Verifies login with valid, invalid, missing, and malformed credentials.</summary>
    [Test]
    public async Task LoginValidatesCredentialsAndInput()
    {
        var credential = new Credential { Email = "user@example.com" };
        credential.PasswordHash = new PasswordHasher<Credential>().HashPassword(credential, "correct password");
        await File.WriteAllTextAsync(Path.Combine(_directory, "Data", "credential.json"),
            System.Text.Json.JsonSerializer.Serialize(new[] { credential }));

        using var valid = await _client.PostAsJsonAsync("/api/auth/login", new { email = "USER@example.com", password = "correct password" });
        using var wrong = await _client.PostAsJsonAsync("/api/auth/login", new { email = "user@example.com", password = "wrong" });
        using var unknown = await _client.PostAsJsonAsync("/api/auth/login", new { email = "other@example.com", password = "correct password" });
        using var missing = await _client.PostAsJsonAsync("/api/auth/login", new { email = "user@example.com" });
        using var malformed = await _client.PostAsync("/api/auth/login", new StringContent("{", System.Text.Encoding.UTF8, "application/json"));
        Assert.Multiple(() =>
        {
            Assert.That(valid.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(wrong.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(malformed.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        });
    }

    /// <summary>Verifies that missing or invalid credential files cause server errors.</summary>
    [Test]
    public async Task LoginFailsWhenCredentialFileIsMissingOrInvalid()
    {
        using var missing = await _client.PostAsJsonAsync("/api/auth/login", new { email = "user@example.com", password = "password" });
        await File.WriteAllTextAsync(Path.Combine(_directory, "Data", "credential.json"), "not json");
        using var invalid = await _client.PostAsJsonAsync("/api/auth/login", new { email = "user@example.com", password = "password" });
        Assert.Multiple(() =>
        {
            Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
            Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        });
    }

    /// <summary>
    /// Disposes the test server and removes its temporary data directory.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    /// <summary>
    /// Verifies that the HTTP endpoints create, read, update, and delete an item.
    /// </summary>
    [Test]
    public async Task CrudEndpointsCreateReadUpdateAndDeleteItem()
    {
        await AuthenticateAsync();
        using var initial = await _client.GetAsync("/api/todos");
        Assert.That(initial.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await initial.Content.ReadFromJsonAsync<List<TodoItem>>(), Is.Empty);

        using var createdResponse = await _client.PostAsJsonAsync("/api/todos", new CreateTodoRequest { Title = "First task", Notes = "Details" });
        Assert.That(createdResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var created = (await createdResponse.Content.ReadFromJsonAsync<TodoItem>())!;
        Assert.That(createdResponse.Headers.Location?.ToString(), Is.EqualTo($"/api/todos/{created.Id}"));

        using var getResponse = await _client.GetAsync($"/api/todos/{created.Id}");
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await getResponse.Content.ReadFromJsonAsync<TodoItem>())!.Title, Is.EqualTo("First task"));
        var all = await _client.GetFromJsonAsync<List<TodoItem>>("/api/todos");
        Assert.That(all!.Select(item => item.Id), Is.EqualTo(new[] { created.Id }));

        using var updateResponse = await _client.PutAsJsonAsync($"/api/todos/{created.Id}", new UpdateTodoRequest { Title = "Updated", IsComplete = true });
        Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var updated = (await updateResponse.Content.ReadFromJsonAsync<TodoItem>())!;
        Assert.Multiple(() =>
        {
            Assert.That(updated.Id, Is.EqualTo(created.Id));
            Assert.That(updated.Title, Is.EqualTo("Updated"));
            Assert.That(updated.IsComplete, Is.True);
        });
        var persisted = await _client.GetFromJsonAsync<TodoItem>($"/api/todos/{created.Id}");
        Assert.That(persisted!.Title, Is.EqualTo("Updated"));

        using var deleteResponse = await _client.DeleteAsync($"/api/todos/{created.Id}");
        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        using var afterDelete = await _client.GetAsync($"/api/todos/{created.Id}");
        Assert.That(afterDelete.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>
    /// Verifies that requests for a missing item return not found.
    /// </summary>
    [Test]
    public async Task MissingItemReturnsNotFoundForGetPutAndDelete()
    {
        await AuthenticateAsync();
        var url = $"/api/todos/{Guid.NewGuid()}";
        using var get = await _client.GetAsync(url);
        using var put = await _client.PutAsJsonAsync(url, new UpdateTodoRequest { Title = "Missing" });
        using var delete = await _client.DeleteAsync(url);
        Assert.Multiple(() =>
        {
            Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    /// <summary>
    /// Verifies that invalid identifiers and malformed JSON requests are rejected.
    /// </summary>
    [Test]
    public async Task InvalidIdentifiersAndMalformedJsonAreRejected()
    {
        await AuthenticateAsync();
        using var invalidId = await _client.GetAsync("/api/todos/not-a-guid");
        using var invalidJson = await _client.PostAsync("/api/todos", new StringContent("{", System.Text.Encoding.UTF8, "application/json"));
        Assert.Multiple(() =>
        {
            Assert.That(invalidId.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(invalidJson.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        });
    }

    /// <summary>Verifies that TODO endpoints reject missing and invalid bearer tokens.</summary>
    [Test]
    public async Task TodoEndpointsRejectMissingAndInvalidTokens()
    {
        using var missing = await _client.GetAsync("/api/todos");
        var url = $"/api/todos/{Guid.NewGuid()}";
        using var get = await _client.GetAsync(url);
        using var create = await _client.PostAsJsonAsync("/api/todos", new CreateTodoRequest { Title = "Task" });
        using var update = await _client.PutAsJsonAsync(url, new UpdateTodoRequest { Title = "Task" });
        using var delete = await _client.DeleteAsync(url);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        using var invalid = await _client.PostAsJsonAsync("/api/todos", new CreateTodoRequest { Title = "Task" });
        Assert.Multiple(() =>
        {
            Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(update.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    /// <summary>Verifies that TODO endpoints reject an expired bearer token.</summary>
    [Test]
    public async Task TodoEndpointsRejectExpiredTokens()
    {
        await WriteCredentialAsync();
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Configure<BearerTokenOptions>(BearerTokenDefaults.AuthenticationScheme, options =>
                options.BearerTokenExpiration = TimeSpan.FromSeconds(-1))));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = "user@example.com", password = "correct password" });
        var token = await login.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        using var result = await client.GetAsync("/api/todos");
        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>Creates test credentials and authenticates the test client.</summary>
    private async Task AuthenticateAsync()
    {
        await WriteCredentialAsync();
        using var response = await _client.PostAsJsonAsync("/api/auth/login", new { email = "user@example.com", password = "correct password" });
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
    }

    /// <summary>Writes a test credential to the isolated data directory.</summary>
    private async Task WriteCredentialAsync()
    {
        var credential = new Credential { Email = "user@example.com" };
        credential.PasswordHash = new PasswordHasher<Credential>().HashPassword(credential, "correct password");
        await File.WriteAllTextAsync(Path.Combine(_directory, "Data", "credential.json"),
            System.Text.Json.JsonSerializer.Serialize(new[] { credential }));
    }

    /// <summary>Represents the access token returned by the login endpoint.</summary>
    /// <param name="AccessToken">The API access token.</param>
    private sealed record TokenResponse(string AccessToken);

    /// <summary>
    /// Provides the minimal hosting environment required by the endpoint tests.
    /// </summary>
    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "TodoList.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
