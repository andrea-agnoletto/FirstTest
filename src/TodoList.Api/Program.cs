using System;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TodoList.Api.Controllers;
using TodoList.Api.Models;
using TodoList.Api.Services;

if (args.Length == 1 && args[0] == "--hash-password")
{
    Console.Write("Password: ");
    var password = new System.Text.StringBuilder();
    ConsoleKeyInfo key;
    while ((key = Console.ReadKey(intercept: true)).Key != ConsoleKey.Enter)
    {
        if (key.Key == ConsoleKey.Backspace && password.Length > 0) password.Length--;
        else if (!char.IsControl(key.KeyChar)) password.Append(key.KeyChar);
    }
    Console.WriteLine();
    if (password.Length == 0) throw new ArgumentException("Password must not be empty.");
    Console.WriteLine(new PasswordHasher<Credential>().HashPassword(new Credential(), password.ToString()));
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<ITodoStore, JsonTodoStore>();
builder.Services.AddSingleton<IAuthenticationService, JsonAuthenticationService>();
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme).AddBearerToken(options =>
    options.BearerTokenExpiration = TimeSpan.FromMinutes(30));
builder.Services.AddAuthorization();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetValue<string>("ClientOrigin") ?? "https://localhost:5002", "http://localhost:5001")
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapPost("/api/auth/login", AuthController.LoginAsync)
    .WithName("Login").WithSummary("Verify an email and password");

var todos = app.MapGroup("/api/todos");
todos.MapGet("/", TodosCrudController.GetAllAsync);
todos.MapGet("/{id:guid}", TodosCrudController.GetAsync);
todos.MapPost("/", TodosCrudController.CreateAsync);
todos.MapPut("/{id:guid}", TodosCrudController.UpdateAsync);
todos.MapDelete("/{id:guid}", TodosCrudController.DeleteAsync);

app.Run();

/// <summary>
/// Exposes the generated entry point for integration testing.
/// </summary>
public partial class Program;
