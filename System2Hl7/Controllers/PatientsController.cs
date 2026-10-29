
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NHapi.Base.Parser;
using NHapi.Model.V251.Message;
using System.Globalization;
using System.Text;
using System2Hl7.Data;
using System2Hl7.Dto;
using System2Hl7.Model;

namespace System2Hl7.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PatientsController : ControllerBase
    {
        private readonly DataContext _context;

        public PatientsController(
            DataContext context,
            IConfiguration configuration,
            HttpClient httpClient)
        {
            _context = context;
        }

        [HttpPost("messages")]
        [Consumes("text/plain")]
        [Produces("text/plain")]
        public async Task<IActionResult> ReceiveMessage()
        {
            Console.WriteLine("========== RECEIVE HL7 MESSAGE ==========");

            string hl7Message;

            using (var reader = new StreamReader(Request.Body))
            {
                hl7Message = await reader.ReadToEndAsync();
            }

            if (string.IsNullOrWhiteSpace(hl7Message))
            {
                Console.WriteLine("ERROR: Empty HL7 message.");

                return BadRequest("HL7 message is empty.");
            }

            string messageId = "UNKNOWN";

            try
            {
                Console.WriteLine("Incoming HL7 message:");
                Console.WriteLine(hl7Message);

                var parser = new PipeParser();
                var parsedMessage = parser.Parse(hl7Message);

                // This endpoint expects ADT^A04.
                if (parsedMessage is not ADT_A01 adt)
                {
                    Console.WriteLine(
                        $"ERROR: Unexpected message type: {parsedMessage.GetType().Name}");

                    return BadRequest(
                        "Expected an HL7 ADT_A04 message.");
                }

                messageId =
                    adt.MSH.MessageControlID.Value ?? "UNKNOWN";

                var patientId = adt.PID.GetPatientIdentifierList(0).IDNumber.Value;

                var familyName =
                    adt.PID.GetPatientName(0)
                        .FamilyName.Surname.Value;

                var givenName =
                    adt.PID.GetPatientName(0)
                        .GivenName.Value;

                var dateOfBirth =
                    adt.PID.DateTimeOfBirth.Time.Value;

                var gender =
                    adt.PID.AdministrativeSex.Value;

                var address = adt.PID.GetPatientAddress(0).StreetAddress.StreetOrMailingAddress.Value;

                var phoneNumber = adt.PID
                 .GetPhoneNumberHome(0)
                 .TelephoneNumber.Value;

                Console.WriteLine($"Message ID: {messageId}");
                Console.WriteLine($"Patient ID: {patientId}");
                Console.WriteLine($"First name: {givenName}");
                Console.WriteLine($"Last name: {familyName}");
                Console.WriteLine($"Date of birth: {dateOfBirth}");
                Console.WriteLine($"Gender: {gender}");

                if (string.IsNullOrWhiteSpace(patientId))
                {
                    return CreateAck(
                        messageId,
                        "AE",
                        "Patient ID is required.");
                }

                // Check whether this patient already exists.
                var exists = await _context.Patients
                    .AnyAsync(p =>
                        p.SourcePatientId == patientId);

                Console.WriteLine(
                    $"Patient already exists: {exists}");

                if (exists)
                {
                    Console.WriteLine(
                        "STOPPED: Duplicate patient ID.");

                    return CreateAck(
                        messageId,
                        "AE",
                        "Patient already exists.");
                }

                // Accept both HL7 yyyyMMdd and yyyy-MM-dd.
                if (!DateOnly.TryParseExact(
                    dateOfBirth,
                    new[] { "yyyyMMdd", "yyyy-MM-dd" },
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var dob))
                {
                    Console.WriteLine(
                        $"ERROR: Invalid date of birth: {dateOfBirth}");

                    return CreateAck(
                        messageId,
                        "AE",
                        $"Invalid date of birth: {dateOfBirth}");
                }

                var patient = new Patient
                {
                    SourcePatientId = patientId,
                    FirstName = givenName ?? string.Empty,
                    LastName = familyName ?? string.Empty,
                    DateOfBirth = dob,
                    Gender = gender,
                    Address = address,
                    PhoneNumber = phoneNumber
                };

                Console.WriteLine(
                    "Creating patient database record...");

                _context.Patients.Add(patient);

                Console.WriteLine(
                    "Calling SaveChangesAsync...");

                var rowsAffected =
                    await _context.SaveChangesAsync();

                Console.WriteLine(
                    $"SaveChangesAsync completed. Rows affected: {rowsAffected}");

                Console.WriteLine(
                    $"SAVED! Patient database ID: {patient.PatientId}");

                return CreateAck(
                    messageId,
                    "AA",
                    "Patient saved successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine(
                    "ERROR PROCESSING HL7 MESSAGE:");

                Console.WriteLine(ex.ToString());

                return CreateAck(
                    messageId,
                    "AE",
                    $"Failed to process or save patient: {ex.Message}");
            }
        }

        private ContentResult CreateAck(
            string messageId,
            string code,
            string text)
        {
            var ack = BuildAck(new AckDto
            {
                MessageId = messageId,
                Code = code,
                Text = text
            });

            Console.WriteLine("Sending HL7 ACK:");
            Console.WriteLine(ack);

            return Content(
                ack,
                "text/plain",
                Encoding.UTF8);
        }

        private static string BuildAck(AckDto dto)
        {
            return
                $"MSH|^~\\&|System2|HospitalB|System1|HospitalA|{DateTime.UtcNow:yyyyMMddHHmmss}||ACK^A04|ACK{Guid.NewGuid():N}|P|2.5.1\r" +
                $"MSA|{dto.Code}|{dto.MessageId}|{dto.Text}\r";
        }
    }
}
