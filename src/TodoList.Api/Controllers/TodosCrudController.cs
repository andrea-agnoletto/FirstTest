using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using TodoList.Api.Models;
using TodoList.Api.Services;

namespace TodoList.Api.Controllers;

/// <summary>Handles the TODO endpoints.</summary>
public static class TodosCrudController
{
    [Authorize]
    public static async Task<IResult> GetAllAsync(ITodoStore store, CancellationToken ct) =>
        Results.Ok(await store.GetAllAsync(ct));

    [Authorize]
    public static async Task<IResult> GetAsync(Guid id, ITodoStore store, CancellationToken ct) =>
        await store.GetAsync(id, ct) is { } item ? Results.Ok(item) : Results.NotFound();

    [Authorize]
    public static async Task<IResult> CreateAsync(CreateTodoRequest request, ITodoStore store, CancellationToken ct)
    {
        var item = await store.CreateAsync(request, ct);
        return Results.Created($"/api/todos/{item.Id}", item);
    }

    [Authorize]
    public static async Task<IResult> UpdateAsync(Guid id, UpdateTodoRequest request, ITodoStore store, CancellationToken ct) =>
        await store.UpdateAsync(id, request, ct) is { } item ? Results.Ok(item) : Results.NotFound();

    [Authorize]
    public static async Task<IResult> DeleteAsync(Guid id, ITodoStore store, CancellationToken ct) =>
        await store.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound();
}
