using Messaging;
using Microsoft.EntityFrameworkCore;
using Payments.Infrastructure;
using Payments.Presentation;
using Payments.UseCases;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
var connection = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Database");
builder.Services.AddDbContext<PaymentsDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<OutboxDbContext>(sp => sp.GetRequiredService<PaymentsDbContext>());
builder.Services.AddScoped<IAccountRepository, AccountRepository>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<ProcessPayment>();
builder.Services.AddScoped<IEventProcessor, PaymentRequestConsumer>();
builder.Services.AddSingleton(new Topics("payment-requested", "payment-completed", "payments"));
builder.Services.AddHostedService<OutboxPublisher>();
builder.Services.AddHostedService<EventConsumer>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("payments");

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<PaymentsDbContext>().Database.MigrateAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapOpenApi();
app.MapPayments();
app.Run();
