using Microsoft.EntityFrameworkCore;
using Orders.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Orders.UseCases;

namespace Orders.Presentation;

public record CreateOrderRequest(decimal Amount, string Description);

public static class Endpoints
{
    public static void MapOrders(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders").WithTags("Orders");
        group.MapPost("/", async ([FromHeader(Name = "X-User-Id")] Guid user, CreateOrderRequest request, CreateOrder create, CancellationToken token) =>
        {
            if (!Valid(request.Amount)) return Results.BadRequest("Enter a positive amount with at most two decimal places.");
            if (string.IsNullOrWhiteSpace(request.Description)) return Results.BadRequest("Enter an order description.");
            var order = await create.Execute(user, request.Amount, request.Description, token);
            return Results.Accepted($"/api/orders/{order.Id}", order);
        }).Produces<Orders.Entities.Order>(202).Produces(400);

        group.MapGet("/", ([FromHeader(Name = "X-User-Id")] Guid user, OrdersDbContext db, CancellationToken token) =>
            db.Orders.AsNoTracking().Where(o => o.UserId == user)
                .OrderByDescending(o => EF.Property<DateTime>(o, "CreatedAt")).ThenBy(o => o.Id).ToListAsync(token));

        group.MapGet("/{id:guid}", async ([FromHeader(Name = "X-User-Id")] Guid user, Guid id, OrdersDbContext db, CancellationToken token) =>
            await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.UserId == user && o.Id == id, token) is { } order ? Results.Ok(order) : Results.NotFound())
            .Produces<Orders.Entities.Order>().Produces(404);
    }

    private static bool Valid(decimal amount) => amount > 0 && amount <= 9999999999999999.99m && decimal.Round(amount, 2) == amount;
}
