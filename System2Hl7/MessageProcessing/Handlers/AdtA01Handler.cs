
using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System.Globalization;
using System2Hl7.Data;
using System2Hl7.Dto;
using System2Hl7.MessageProcessing.Interfaces;
using System2Hl7.Model;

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
        // 1. Check message type.
        if (message is not ADT_A01 adt)
        {
            throw new ArgumentException(
                "Expected ADT_A01 message.");
        }

        // ==========================================
        // 2. Extract patient information (PID)
        // ==========================================

        var patientId =
            adt.PID.GetPatientIdentifierList(0)
                .IDNumber.Value;

        Console.WriteLine("Extracted Patient ID: " + patientId);

        if (string.IsNullOrWhiteSpace(patientId))
        {
            throw new InvalidOperationException(
                "Patient ID is required.");
        }

        var givenName =
            adt.PID.GetPatientName(0)
                .GivenName.Value;

        var familyName =
            adt.PID.GetPatientName(0)
                .FamilyName.Surname.Value;

        var dateOfBirthValue =
            adt.PID.DateTimeOfBirth.Time.Value;

        var gender =
            adt.PID.AdministrativeSex.Value;

        var address =
            adt.PID.GetPatientAddress(0)
                .StreetAddress.StreetOrMailingAddress.Value;

        var phoneNumber =
            adt.PID.GetPhoneNumberHome(0)
                .TelephoneNumber.Value;

        if (string.IsNullOrWhiteSpace(givenName) ||
            string.IsNullOrWhiteSpace(familyName))
        {
            throw new InvalidOperationException(
                "Patient first name and last name are required.");
        }

        // DOB is optional in our database.
        DateOnly? dob = null;

        if (!string.IsNullOrWhiteSpace(dateOfBirthValue))
        {
            var datePart = dateOfBirthValue.Length >= 8
                ? dateOfBirthValue[..8]
                : dateOfBirthValue;

            if (!DateOnly.TryParseExact(
                datePart,
                "yyyyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedDob))
            {
                throw new InvalidOperationException(
                    "Invalid date of birth.");
            }

            dob = parsedDob;
        }

        // ==========================================
        // 3. Find or create patient
        // ==========================================

        var patient =
            await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == patientId,
                cancellationToken);

        if (patient is null)
        {
            patient = new Patient
            {
                SourcePatientId = patientId,
                FirstName = givenName,
                LastName = familyName,
                DateOfBirth = dob,
                Gender = gender,
                Address = address,
                PhoneNumber = phoneNumber
            };

            _context.Patients.Add(patient);
        }

        // ==========================================
        // 4. Extract visit information (PV1)
        // ==========================================

        var patientClassCode =
            adt.PV1.PatientClass.Value;

        var patientClass = patientClassCode switch
        {
            "I" => PatientClass.InPatient,
            "O" => PatientClass.OutPatient,
            "E" => PatientClass.Emergency,
            "P" => PatientClass.Preadmit,

            _ => throw new InvalidOperationException(
                $"Unsupported patient class: {patientClassCode}")
        };

        var location = adt.PV1.AssignedPatientLocation;

        var assignedLocation = string.Join("^",
            new[]
            {
                location.PointOfCare.Value,
                location.Room.Value,
                location.Bed.Value,
                location.Facility.NamespaceID.Value
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

        var visitNumber =
            adt.PV1.VisitNumber.IDNumber.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
        {
            throw new InvalidOperationException(
                "Visit number is required.");
        }

        // ==========================================
        // 5. Find doctor using PV1-7
        // ==========================================

        var doctorExternalId =
            adt.PV1.GetAttendingDoctor(0)
                .IDNumber.Value;

        Doctor? doctor = null;

        if (!string.IsNullOrWhiteSpace(doctorExternalId))
        {
            doctor = await _context.Doctors.FirstOrDefaultAsync(
                d => d.ExternalDoctorId == doctorExternalId,
                cancellationToken);

            if (doctor is null)
            {
                throw new InvalidOperationException(
                    $"Doctor {doctorExternalId} was not found.");
            }
        }

        // ==========================================
        // 6. Check duplicate visit
        // ==========================================

        var existingVisit =
            await _context.PatientVisits.AnyAsync(
                v => v.VisitNumber == visitNumber,
                cancellationToken);

        if (existingVisit)
        {
            throw new InvalidOperationException(
                "This visit is already registered.");
        }

        // ==========================================
        // 7. Create patient visit
        // ==========================================

        var visit = new PatientVisit
        {
            Patient = patient,
            Doctor = doctor,
            PatientClass = patientClass,
            AssignedLocation = assignedLocation,
            VisitNumber = visitNumber,
            VisitDate = DateTime.UtcNow,
            Status = VisitStatus.Admitted
        };

        _context.PatientVisits.Add(visit);

        // ==========================================
        // 8. Save everything
        // ==========================================

        await _context.SaveChangesAsync(cancellationToken);
    }
}
