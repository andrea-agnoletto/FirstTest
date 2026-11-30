using System;
using System.Net.Http;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using TodoList.Web;
using TodoList.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.Services.AddScoped<AuthenticationService>();
builder.Services.AddScoped(sp => new HttpClient(new AuthenticationHandler(sp.GetRequiredService<AuthenticationService>()) { InnerHandler = new HttpClientHandler() })
    { BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"] ?? "https://localhost:7001/") });
builder.Services.AddScoped<TodoApiClient>();
await builder.Build().RunAsync();
