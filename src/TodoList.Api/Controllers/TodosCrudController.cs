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
    /// <summary>Retrieves all TODO items for an authenticated request.</summary>
    /// <param name="store">The store containing the items.</param>
    /// <param name="ct">A token used to cancel the operation.</param>
    /// <returns>An OK result containing the items.</returns>
    [Authorize]
    public static async Task<IResult> GetAllAsync(ITodoStore store, CancellationToken ct) =>
        Results.Ok(await store.GetAllAsync(ct));

    /// <summary>Retrieves a TODO item by identifier.</summary>
    /// <param name="id">The identifier of the item.</param>
    /// <param name="store">The store containing the item.</param>
    /// <param name="ct">A token used to cancel the operation.</param>
    /// <returns>An OK result containing the item, or not found.</returns>
    [Authorize]
    public static async Task<IResult> GetAsync(Guid id, ITodoStore store, CancellationToken ct) =>
        await store.GetAsync(id, ct) is { } item ? Results.Ok(item) : Results.NotFound();

    /// <summary>Creates a TODO item.</summary>
    /// <param name="request">The values used to create the item.</param>
    /// <param name="store">The store in which to create the item.</param>
    /// <param name="ct">A token used to cancel the operation.</param>
    /// <returns>A created result containing the item and its location.</returns>
    [Authorize]
    public static async Task<IResult> CreateAsync(CreateTodoRequest request, ITodoStore store, CancellationToken ct)
    {
        var item = await store.CreateAsync(request, ct);
        return Results.Created($"/api/todos/{item.Id}", item);
    }

    /// <summary>Updates a TODO item by identifier.</summary>
    /// <param name="id">The identifier of the item.</param>
    /// <param name="request">The values to apply to the item.</param>
    /// <param name="store">The store containing the item.</param>
    /// <param name="ct">A token used to cancel the operation.</param>
    /// <returns>An OK result containing the updated item, or not found.</returns>
    [Authorize]
    public static async Task<IResult> UpdateAsync(Guid id, UpdateTodoRequest request, ITodoStore store, CancellationToken ct) =>
        await store.UpdateAsync(id, request, ct) is { } item ? Results.Ok(item) : Results.NotFound();

    /// <summary>Deletes a TODO item by identifier.</summary>
    /// <param name="id">The identifier of the item.</param>
    /// <param name="store">The store containing the item.</param>
    /// <param name="ct">A token used to cancel the operation.</param>
    /// <returns>No content if the item was deleted, or not found.</returns>
    [Authorize]
    public static async Task<IResult> DeleteAsync(Guid id, ITodoStore store, CancellationToken ct) =>
        await store.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound();
}
