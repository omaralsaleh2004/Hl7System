
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NHapi.Base.Parser;
using NHapi.Model.V251.Segment;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System2Hl7.Dto;
using System2Hl7.Services;

namespace System2Hl7.Messaging;

public class OrmHl7Consumer : BackgroundService
{
    private readonly RabbitMqConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IntegrationConfirmationPublisher _confirmationPublisher;

    public OrmHl7Consumer(
        RabbitMqConnection connection,
        IServiceScopeFactory scopeFactory,
        IntegrationConfirmationPublisher confirmationPublisher)
    {
        _connection = connection;
        _scopeFactory = scopeFactory;
        _confirmationPublisher = confirmationPublisher;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        var connection = await _connection.GetConnectionAsync();

        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: "system2-orm-hl7",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            var message = Encoding.UTF8.GetString(
                eventArgs.Body.ToArray());

            try
            {
                Console.WriteLine("Received ORM message from RabbitMQ:");
                Console.WriteLine(message);

                using var scope = _scopeFactory.CreateScope();

                var processor = scope.ServiceProvider
                    .GetRequiredService<Hl7MessageProcessor>();

                // 1. Process the HL7 message.
                var ack = await processor.ProcessAsync(
                    message,
                    stoppingToken);

                // 2. Extract ACK information.
                var parser = new PipeParser();
                var parsedAck = parser.Parse(ack);

                var msa = (MSA)parsedAck.GetStructure("MSA");

                var ackCode = msa.AcknowledgmentCode.Value;
                var messageId = msa.MessageControlID.Value ?? "UNKNOWN";

                // 3. Extract the original message type.
                var originalParser = new PipeParser();
                var originalMessage = originalParser.Parse(message);

                var originalMsh = (MSH)originalMessage.GetStructure("MSH");

                var messageType =
                    $"{originalMsh.MessageType.MessageCode.Value}^" +
                    $"{originalMsh.MessageType.TriggerEvent.Value}";

                // 4. Publish confirmation to Middleware.
                var confirmation = new IntegrationConfirmationDto
                {
                    MessageId = messageId,
                    MessageType = messageType,
                    AckCode = ackCode,
                    ErrorMessage = ackCode == "AA"
                        ? null
                        : msa.TextMessage.Value,
                    ProcessedAt = DateTime.UtcNow
                };

                await _confirmationPublisher.PublishAsync(
                    confirmation,
                    stoppingToken);

                Console.WriteLine(
                    $"ORM confirmation published: {messageId} - {ackCode}");

                // 5. Acknowledge the RabbitMQ message.
                if (ackCode == "AA" ||
                    ackCode == "AR" ||
                    ackCode == "AE")
                {
                    await channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        cancellationToken: stoppingToken);

                    Console.WriteLine(
                        $"ORM message handled with ACK code: {ackCode}");
                }
                else
                {
                    await channel.BasicNackAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: true,
                        cancellationToken: stoppingToken);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    "ORM RabbitMQ processing error: " + ex);

                await channel.BasicNackAsync(
                    eventArgs.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: "system2-orm-hl7",
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        Console.WriteLine(
            "System2 is listening to system2-orm-hl7...");

        await Task.Delay(
            Timeout.Infinite,
            stoppingToken);
    }
}
