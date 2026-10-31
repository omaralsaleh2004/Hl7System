using NHapi.Base.Model;

namespace System2Hl7.MessageProcessing.Interfaces;

public interface IHl7MessageHandler
{
    string MessageType { get; }

    Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken);
}