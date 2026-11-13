
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NHapi.Base.Parser;
using NHapi.Model.V251.Segment;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System2Hl7.Services;

namespace System2Hl7.Messaging;

public class Hl7RabbitMqConsumer : BackgroundService
{
    private readonly RabbitMqConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;

    public Hl7RabbitMqConsumer(
        RabbitMqConnection connection,
        IServiceScopeFactory scopeFactory)
    {
        _connection = connection;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var connection = await _connection.GetConnectionAsync();

        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: "hl7-queue",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var message = Encoding.UTF8.GetString(eventArgs.Body.ToArray());

            try
            {
                Console.WriteLine("Received message from RabbitMQ:");
                Console.WriteLine(message);

                using var scope = _scopeFactory.CreateScope();

                var processor = scope.ServiceProvider
                    .GetRequiredService<Hl7MessageProcessor>();

                var ack = await processor.ProcessAsync(
                    message,
                    stoppingToken);

                var parser = new PipeParser();
                var parsedAck = parser.Parse(ack);

                var msa = (MSA)parsedAck.GetStructure("MSA");
                var ackCode = msa.AcknowledgmentCode.Value;

                if (ackCode == "AA" || ackCode == "AR")
                {
                    await channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        cancellationToken: stoppingToken);

                    Console.WriteLine(
                        ackCode == "AA"
                            ? "Message processed successfully."
                            : "Message rejected. No retry.");
                }
                else if (ackCode == "AE")
                {
                    Console.WriteLine("Processing error. Retry handling is needed.");

                    // Temporary: stop the infinite loop.
                    await channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        cancellationToken: stoppingToken);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("RabbitMQ processing error: " + ex);

                await channel.BasicNackAsync(
                    eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: "hl7-queue",
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine("System2 is listening to hl7-queue...");

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
