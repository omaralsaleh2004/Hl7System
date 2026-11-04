using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NHapi.Base.Parser;
using System2Hl7.Communication;
using System2Hl7.MessageProcessing;

namespace System2Hl7.Controllers;

[Route("api/hl7")]
[ApiController]
public class Hl7Controller : ControllerBase
{
    private readonly Hl7MessageRouter _router;
    private readonly Hl7AckFactory _ackFactory;

    private readonly IConfiguration _configuration;

    private readonly HttpClient _httpClient;


    public Hl7Controller(
        Hl7MessageRouter router,
        Hl7AckFactory ackFactory,
        IConfiguration configuration,
        HttpClient httpClient)
    {
        _router = router;
        _ackFactory = ackFactory;
        _configuration = configuration;
        _httpClient = httpClient;
    }

    [HttpPost("messages")]
    [Consumes("text/plain")]
    [Produces("text/plain")]
    public async Task<IActionResult> ReceiveMessage(
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);

        var hl7Message = await reader.ReadToEndAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(hl7Message))
        {
            return BadRequest("HL7 message is empty.");
        }

        string messageId = "UNKNOWN";
        string messageType = "UNKNOWN";

        try
        {
            var parser = new PipeParser();
            var parsedMessage = parser.Parse(hl7Message);

            Console.WriteLine("Parsed Message : " + parser.Encode(parsedMessage));
            var msh = (NHapi.Model.V251.Segment.MSH)
                parsedMessage.GetStructure("MSH");

            messageId = msh.MessageControlID.Value ?? "UNKNOWN";

            messageType =
                $"{msh.MessageType.MessageCode.Value}^" +
                $"{msh.MessageType.TriggerEvent.Value}";

            Console.WriteLine($"Received: {messageType}");
            Console.WriteLine($"Message ID: {messageId}");

            await _router.RouteAsync(
                parsedMessage,
                cancellationToken);

            var ack = _ackFactory.Create(
                messageId,
                messageType,
                "AA",
                "Message processed successfully.");

            return Content(ack, "text/plain");
        }
        catch (NotSupportedException ex)
        {
            var ack = _ackFactory.Create(
                messageId,
                messageType,
                "AR",
                ex.Message);

            return Content(ack, "text/plain");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);

            var ack = _ackFactory.Create(
                messageId,
                messageType,
                "AE",
                "Message processing failed. " + ex.Message);

            return Content(ack, "text/plain");
        }
    }

    [HttpPost("send-to-middleware")]
    [Consumes("text/plain")]
    [Produces("text/plain")]
    public async Task<IActionResult> SendToMiddleware(
    CancellationToken cancellationToken)
    {
        try
        {
            using var reader = new StreamReader(Request.Body);

            var hl7Message = await reader.ReadToEndAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(hl7Message))
                return BadRequest("HL7 message is empty.");

            var middlewareUrl =
                _configuration["IntegrationEndpoints:Middleware"];

            var content = new StringContent(
                hl7Message,
                System.Text.Encoding.UTF8,
                "text/plain");

            var response = await _httpClient.PostAsync(
                $"{middlewareUrl}/api/Integration/hl7",
                content,
                cancellationToken);

            var ack = await response.Content.ReadAsStringAsync(
                cancellationToken);

            return Content(ack, "text/plain");
        }
        catch(Exception ex)
        {
            return Content(ex.Message);
        }
    }
}