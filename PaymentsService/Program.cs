using Messaging;
using Npgsql;
using PaymentsService.Application;
using PaymentsService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.EnableAnnotations();
    options.SwaggerDoc("v1", new() { Title = "ВышМаркет — платежи", Version = "v1" });
});
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(
    builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Database")));
builder.Services.AddSingleton(_ => new JetStreamBroker(builder.Configuration["Nats:Url"] ?? "nats://localhost:4222"));
builder.Services.AddSingleton<IAccountRepository, AccountRepository>();
builder.Services.AddSingleton<AccountService>();
builder.Services.AddSingleton<IPaymentProcessor, PaymentProcessor>();
builder.Services.AddHostedService<OutboxPublisher>();
builder.Services.AddHostedService<PaymentRequestConsumer>();
var app = builder.Build();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.Run();
