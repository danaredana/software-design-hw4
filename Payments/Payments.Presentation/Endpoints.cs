using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Payments.Infrastructure;

namespace Payments.Presentation;

public record AmountRequest(decimal Amount);

public static class Endpoints
{
    public static void MapPayments(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/accounts").WithTags("Payments");
        group.MapPost("/", async ([FromHeader(Name = "X-User-Id")] Guid user, PaymentsDbContext db, CancellationToken token) =>
            await db.Database.ExecuteSqlAsync($"INSERT INTO accounts(user_id) VALUES ({user}) ON CONFLICT DO NOTHING", token) == 1
                ? Results.Created("/api/accounts", new Payments.Entities.Account(user, 0)) : Results.Conflict())
            .Produces<Payments.Entities.Account>(201).Produces(409);

        group.MapPost("/top-up", async ([FromHeader(Name = "X-User-Id")] Guid user, AmountRequest request, PaymentsDbContext db, CancellationToken token) =>
        {
            if (!Valid(request.Amount)) return Results.BadRequest("Enter a positive amount with at most two decimal places.");
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var account = db.Accounts.Where(a => a.UserId == user);
            var updated = await account.ExecuteUpdateAsync(
                set => set.SetProperty(a => a.Balance, a => a.Balance + request.Amount), token);
            if (updated == 0) return Results.NotFound();
            var result = await account.AsNoTracking().SingleAsync(token);
            await transaction.CommitAsync(token);
            return Results.Ok(result);
        }).Produces<Payments.Entities.Account>().Produces(400).Produces(404);

        group.MapGet("/", async ([FromHeader(Name = "X-User-Id")] Guid user, PaymentsDbContext db, CancellationToken token) =>
            await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.UserId == user, token) is { } account ? Results.Ok(account) : Results.NotFound())
            .Produces<Payments.Entities.Account>().Produces(404);
    }

    private static bool Valid(decimal amount) => amount > 0 && amount <= 9999999999999999.99m && decimal.Round(amount, 2) == amount;
}
