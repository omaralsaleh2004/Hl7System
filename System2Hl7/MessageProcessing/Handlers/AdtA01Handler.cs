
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
        // 2. Extract patient ID (PID)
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

        // ==========================================
        // 3. Find existing patient
        // ==========================================

        var patient =
            await _context.Patients.FirstOrDefaultAsync(
                p => p.SourcePatientId == patientId,
                cancellationToken);

        if (patient is null)
        {
            throw new InvalidOperationException(
                $"Patient with ID {patientId} was not found. Register the patient first.");
        }

        // ==========================================
        // 4. Extract admission information (PV1)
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

        // PV1-3: Assigned Patient Location
        var location = adt.PV1.AssignedPatientLocation;

        var assignedLocation = string.Join("^",
            new[]
            {
                location.PointOfCare.Value,
                location.Room.Value,
                location.Bed.Value
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

        // PV1-19: Visit Number
        var visitNumber =
            adt.PV1.VisitNumber.IDNumber.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
        {
            throw new InvalidOperationException(
                "Visit number is required.");
        }

        // PV1-44: Admit Date/Time
        var admissionDateValue =
            adt.PV1.AdmitDateTime.Time.Value;

        if (!DateTime.TryParseExact(
            admissionDateValue,
            "yyyyMMddHHmmss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var admissionDate))
        {
            throw new InvalidOperationException(
                "Invalid admission date.");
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
            VisitDate = admissionDate,
            Status = VisitStatus.Admitted
        };

        _context.PatientVisits.Add(visit);

        // ==========================================
        // 8. Save everything
        // ==========================================

        await _context.SaveChangesAsync(cancellationToken);
    }
}
