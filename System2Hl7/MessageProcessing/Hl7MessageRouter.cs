using NHapi.Base.Model;
using NHapi.Model.V251.Segment;
using System2Hl7.MessageProcessing.Interfaces;

namespace System2Hl7.MessageProcessing;

public class Hl7MessageRouter
{
    private readonly Dictionary<string, IHl7MessageHandler> _handlers;

    public Hl7MessageRouter(
        IEnumerable<IHl7MessageHandler> handlers)
    {
        _handlers = handlers.ToDictionary(
            handler => handler.MessageType,
            StringComparer.OrdinalIgnoreCase);
    }

    public async Task RouteAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        foreach (var key in _handlers.Keys)
        {
            Console.WriteLine($"Registered Handler: [{key}]");
        }
        var msh = (MSH)message.GetStructure("MSH");

        var messageType =
            $"{msh.MessageType.MessageCode.Value}^" +
            $"{msh.MessageType.TriggerEvent.Value}";

        if (!_handlers.TryGetValue(messageType, out var handler))
        {
            throw new NotSupportedException(
                $"Unsupported HL7 message type: {messageType}");
        }

        await handler.HandleAsync(message, cancellationToken);
    }
}