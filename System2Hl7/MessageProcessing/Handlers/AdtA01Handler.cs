using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System.Globalization;
using System2Hl7.Data;
using System2Hl7.Model;
using System2Hl7.MessageProcessing.Interfaces;

namespace System2Hl7.MessageProcessing.Handlers;

public class AdtA01Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public string MessageType => "ADT^A01";

    public AdtA01Handler(DataContext context)
    {
        _context = context;
    }

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        if (message is not ADT_A01 adt)
        {
            throw new ArgumentException("Expected ADT_A01 message.");
        }

        var patientId =
            adt.PID.GetPatientIdentifierList(0).IDNumber.Value;

        var givenName =
            adt.PID.GetPatientName(0).GivenName.Value;

        var familyName =
            adt.PID.GetPatientName(0).FamilyName.Surname.Value;

        var dateOfBirth =
            adt.PID.DateTimeOfBirth.Time.Value;

        var gender =
            adt.PID.AdministrativeSex.Value;

        var address =
            adt.PID.GetPatientAddress(0)
                .StreetAddress.StreetOrMailingAddress.Value;

        var phoneNumber =
            adt.PID.GetPhoneNumberHome(0)
                .TelephoneNumber.Value;

        if (string.IsNullOrWhiteSpace(patientId))
        {
            throw new InvalidOperationException("Patient ID is required.");
        }

        var exists = await _context.Patients.AnyAsync(
            p => p.SourcePatientId == patientId,
            cancellationToken);

        if (exists)
        {
            throw new InvalidOperationException("Patient already exists.");
        }

        if (!DateOnly.TryParseExact(
            dateOfBirth,
            new[] { "yyyyMMdd", "yyyy-MM-dd" },
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var dob))
        {
            throw new InvalidOperationException("Invalid date of birth.");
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

        _context.Patients.Add(patient);

        await _context.SaveChangesAsync(cancellationToken);
    }
}