using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NHapi.Base.Parser;
using System2Hl7.Communication;
using System2Hl7.MessageProcessing;
using System2Hl7.Services;

namespace System2Hl7.Controllers;

[Route("api/hl7")]
[ApiController]
public class Hl7Controller : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly Hl7MessageProcessor _processor;

    private readonly HttpClient _httpClient;


    public Hl7Controller(
     Hl7MessageProcessor processor,
     IConfiguration configuration,
     HttpClient httpClient)
    {
        _processor = processor;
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
            return BadRequest("HL7 message is empty.");

        var ack = await _processor.ProcessAsync(
            hl7Message,
            cancellationToken);

        return Content(ack, "text/plain");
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
        catch (Exception ex)
        {
            return Content(ex.Message);
        }
    }
}