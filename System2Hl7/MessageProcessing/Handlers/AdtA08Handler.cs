using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System.Globalization;
using System2Hl7.Data;
using System2Hl7.MessageProcessing.Interfaces;

namespace System2Hl7.Handlers.ADT;

public class AdtA08Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public AdtA08Handler(DataContext context)
    {
        _context = context;
    }

    public string MessageType => "ADT^A08";

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        // 1. Validate message structure.
        if (message is not ADT_A01 adt)
            throw new ArgumentException(
                "Invalid message structure for ADT^A08.");

        // 2. Extract patient ID.
        var sourcePatientId =
            adt.PID.GetPatientIdentifierList(0).IDNumber.Value;

        if (string.IsNullOrWhiteSpace(sourcePatientId))
            throw new ArgumentException("Patient ID is required.");

        // 3. Find existing patient.
        var patient = await _context.Patients
            .FirstOrDefaultAsync(
                p => p.SourcePatientId == sourcePatientId,
                cancellationToken);

        if (patient == null)
            throw new KeyNotFoundException(
                $"Patient with ID {sourcePatientId} was not found.");

        // 4. Extract and update name if supplied.
        var patientName = adt.PID.GetPatientName(0);

        var firstName = patientName.GivenName.Value;
        var lastName = patientName.FamilyName.Surname.Value;

        if (!string.IsNullOrWhiteSpace(firstName))
            patient.FirstName = firstName;

        if (!string.IsNullOrWhiteSpace(lastName))
            patient.LastName = lastName;

        // 5. Extract and update date of birth if supplied.
        var dateOfBirthText = adt.PID.DateTimeOfBirth.Time.Value;

        if (!string.IsNullOrWhiteSpace(dateOfBirthText))
        {
            if (!DateTime.TryParseExact(
                dateOfBirthText,
                "yyyyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedDateOfBirth))
            {
                throw new ArgumentException("Invalid date of birth.");
            }

            patient.DateOfBirth =
                DateOnly.FromDateTime(parsedDateOfBirth);
        }

        // 6. Extract and update gender if supplied.
        var genderCode = adt.PID.AdministrativeSex.Value;

        if (!string.IsNullOrWhiteSpace(genderCode))
        {
            patient.Gender = genderCode switch
            {
                "M" => "Male",
                "F" => "Female",
                "U" => "Unknown",
                _ => throw new ArgumentException(
                    "Invalid gender value.")
            };
        }

        // 7. Extract and update address if supplied.
        var address = adt.PID
            .GetPatientAddress(0)
            .StreetAddress
            .StreetOrMailingAddress
            .Value;

        if (!string.IsNullOrWhiteSpace(address))
            patient.Address = address;

        // 8. Extract and update phone if supplied.
        var phoneNumber = adt.PID
            .GetPhoneNumberHome(0)
            .TelephoneNumber
            .Value;

        if (!string.IsNullOrWhiteSpace(phoneNumber))
            patient.PhoneNumber = phoneNumber;

        // 9. Save changes.
        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"Patient {sourcePatientId} demographics updated successfully.");
    }
}