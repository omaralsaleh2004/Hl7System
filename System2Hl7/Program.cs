using Microsoft.EntityFrameworkCore;
using System2Hl7.Communication;
using System2Hl7.Data;
using System2Hl7.Handlers.ADT;
using System2Hl7.MessageProcessing;
using System2Hl7.MessageProcessing.Handlers;
using System2Hl7.MessageProcessing.Interfaces;
using System2Hl7.Messaging;
using System2Hl7.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();

builder.Services.AddHttpClient();

builder.Services.AddDbContext<DataContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    ));

builder.Services.AddScoped<IHl7MessageHandler, AdtA01Handler>();

builder.Services.AddScoped<IHl7MessageHandler, AdtA04Handler>();

builder.Services.AddScoped<IHl7MessageHandler, AdtA02Handler>();

builder.Services.AddScoped<IHl7MessageHandler, AdtA03Handler>();

builder.Services.AddScoped<IHl7MessageHandler, AdtA08Handler>();

builder.Services.AddScoped<IHl7MessageHandler, AdtA06Handler>();

builder.Services.AddScoped<
    IHl7MessageHandler,
    AdtA07Handler>();

builder.Services.AddScoped<IHl7MessageHandler, AdtA11Handler>();

builder.Services.AddScoped<IHl7MessageHandler, AdtA12Handler>();

builder.Services.AddScoped<IHl7MessageHandler, AdtA13Handler>();

builder.Services.AddScoped<
    IHl7MessageHandler,
    OrmO01Handler>();


// Router and ACK factory
builder.Services.AddScoped<Hl7MessageRouter>();
builder.Services.AddScoped<Hl7AckFactory>();


builder.Services.AddSingleton<RabbitMqConnection>();
builder.Services.AddScoped<Hl7MessageProcessor>();
builder.Services.AddHostedService<AdtHl7Consumer>();
builder.Services.AddHostedService<OrmHl7Consumer>();
builder.Services.AddSingleton<IntegrationConfirmationPublisher>();

builder.Services.AddHttpClient();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
