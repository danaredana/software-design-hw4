using Contracts;
using Microsoft.EntityFrameworkCore;
using Payments.Entities;
using Payments.Infrastructure;
using Payments.UseCases;

if (args.Contains("poison"))
{
    await PoisonMessages.Run();
    return;
}

var options = new DbContextOptionsBuilder<PaymentsDbContext>()
    .UseNpgsql("Host=payments-db;Database=payments;Username=payments;Password=local-dev;Application Name=concurrent-test;GSS Encryption Mode=Disable")
    .Options;
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
var token = timeout.Token;
var user = Guid.NewGuid();
await using var control = new PaymentsDbContext(options);
control.Accounts.Add(new Account(user, 100));
await control.SaveChangesAsync(token);
await using var transaction = await control.Database.BeginTransactionAsync(token);
await control.Database.ExecuteSqlAsync($"SELECT 1 FROM accounts WHERE user_id = {user} FOR UPDATE", token);
var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };
var tasks = ids.Select(async id =>
{
    await using var db = new PaymentsDbContext(options);
    var request = new PaymentRequested(id, user, 70);
    await new ProcessPayment(new PaymentRepository(db)).Execute(Guid.NewGuid(), request, token);
}).ToArray();

await using var observer = new PaymentsDbContext(options);
while (await observer.Database.SqlQueryRaw<int>("""
    SELECT count(*)::int AS "Value" FROM pg_stat_activity
    WHERE application_name = 'concurrent-test' AND wait_event_type = 'Lock'
      AND query LIKE 'UPDATE accounts%'
    """).SingleAsync(token) != 2)
    await Task.Delay(50, token);

await transaction.CommitAsync(token);
await Task.WhenAll(tasks);
var balance = await observer.Accounts.Where(a => a.UserId == user).Select(a => a.Balance).SingleAsync();
var paid = await observer.PaymentResults.Where(p => ids.Contains(p.OrderId)).Select(p => p.Paid).ToListAsync();
if (balance != 30 || paid.Count != 2 || paid.Count(value => value) != 1) throw new Exception("Invalid result");
Console.WriteLine("Two overlapping UPDATEs observed; one paid, one declined; final balance 30.");
