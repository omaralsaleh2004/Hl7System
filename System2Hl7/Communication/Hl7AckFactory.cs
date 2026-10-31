using System2Hl7.Dto;

namespace System2Hl7.Communication;

public class Hl7AckFactory
{
    public string Create(
        string messageId,
        string messageType,
        string code,
        string text)
    {
        var ackMessageType = messageType == "ADT^A01"
            ? "ACK^A01"
            : "ACK";

        return
            $"MSH|^~\\&|System2|HospitalB|Middleware|HospitalA|{DateTime.UtcNow:yyyyMMddHHmmss}||{ackMessageType}|ACK{Guid.NewGuid():N}|P|2.5.1\r" +
            $"MSA|{code}|{messageId}|{text}\r";
    }
}