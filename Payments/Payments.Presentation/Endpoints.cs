using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Payments.UseCases;

namespace Payments.Presentation;

public record AmountRequest(decimal Amount);

public static class Endpoints
{
    public static void MapPayments(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/accounts").WithTags("Payments");
        group.MapPost("/", async ([FromHeader(Name = "X-User-Id")] Guid user, IAccountRepository accounts, CancellationToken token) =>
            await accounts.Create(user, token)
                ? Results.Created("/api/accounts", new Payments.Entities.Account(user, 0)) : Results.Conflict())
            .Produces<Payments.Entities.Account>(201).Produces(409);

        group.MapPost("/top-up", async ([FromHeader(Name = "X-User-Id")] Guid user, AmountRequest request, IAccountRepository accounts, CancellationToken token) =>
        {
            if (!Valid(request.Amount)) return Results.BadRequest("Enter a positive amount with at most two decimal places.");
            return await accounts.TopUp(user, request.Amount, token) is { } account
                ? Results.Ok(account) : Results.NotFound();
        }).Produces<Payments.Entities.Account>().Produces(400).Produces(404);

        group.MapGet("/", async ([FromHeader(Name = "X-User-Id")] Guid user, IAccountRepository accounts, CancellationToken token) =>
            await accounts.Get(user, token) is { } account ? Results.Ok(account) : Results.NotFound())
            .Produces<Payments.Entities.Account>().Produces(404);
    }

    private static bool Valid(decimal amount) => amount > 0 && amount <= 9999999999999999.99m && decimal.Round(amount, 2) == amount;
}
