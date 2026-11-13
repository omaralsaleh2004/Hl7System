
using NHapi.Base.Parser;
using NHapi.Model.V251.Segment;
using System2Hl7.Communication;
using System2Hl7.MessageProcessing;

namespace System2Hl7.Services;

public class Hl7MessageProcessor
{
    private readonly Hl7MessageRouter _router;
    private readonly Hl7AckFactory _ackFactory;

    public Hl7MessageProcessor(
        Hl7MessageRouter router,
        Hl7AckFactory ackFactory)
    {
        _router = router;
        _ackFactory = ackFactory;
    }

    public async Task<string> ProcessAsync(
        string hl7Message,
        CancellationToken cancellationToken)
    {
        string messageId = "UNKNOWN";
        string messageType = "UNKNOWN";

        try
        {
            var parser = new PipeParser();
            var parsedMessage = parser.Parse(hl7Message);

            var msh = (MSH)parsedMessage.GetStructure("MSH");

            messageId = msh.MessageControlID.Value ?? "UNKNOWN";

            messageType =
                $"{msh.MessageType.MessageCode.Value}^" +
                $"{msh.MessageType.TriggerEvent.Value}";

            Console.WriteLine($"Received: {messageType}");
            Console.WriteLine($"Message ID: {messageId}");

            await _router.RouteAsync(
                parsedMessage,
                cancellationToken);

            return _ackFactory.Create(
                messageId,
                messageType,
                "AA",
                "Message processed successfully.");
        }
        catch (NotSupportedException ex)
        {
            return _ackFactory.Create(
                messageId,
                messageType,
                "AR",
                ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return _ackFactory.Create(
                messageId,
                messageType,
                "AR",
                ex.Message);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);

            return _ackFactory.Create(
                messageId,
                messageType,
                "AE",
                "Message processing failed. " + ex.Message);
        }
    }
}
