using Messaging;
using Microsoft.EntityFrameworkCore;
using Orders.Infrastructure;
using Orders.Presentation;
using Orders.UseCases;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
var connection = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Database");
builder.Services.AddDbContext<OrdersDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<OutboxDbContext>(sp => sp.GetRequiredService<OrdersDbContext>());
builder.Services.AddScoped<CreateOrder>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<ApplyPaymentResult>();
builder.Services.AddScoped<IEventProcessor, PaymentResultConsumer>();
builder.Services.AddSingleton(new Topics("payment-completed", "payment-requested", "orders"));
builder.Services.AddHostedService<OutboxPublisher>();
builder.Services.AddHostedService<EventConsumer>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("orders");

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
    await scope.ServiceProvider.GetRequiredService<OrdersDbContext>().Database.MigrateAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapOpenApi();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/orders.json", "Orders Service");
    options.SwaggerEndpoint("/openapi/payments.json", "Payments Service");
    options.DefaultModelsExpandDepth(-1);
});
app.MapOrders();
app.Run();
