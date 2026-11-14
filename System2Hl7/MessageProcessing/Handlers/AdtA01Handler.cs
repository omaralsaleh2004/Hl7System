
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

        if (string.IsNullOrWhiteSpace(patientId))
        {
            throw new InvalidOperationException(
                "Patient ID is required.");
        }

        Console.WriteLine("Extracted Patient ID: " + patientId);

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
                $"Patient {patientId} was not found. Register the patient first.");
        }

        // ==========================================
        // 4. Validate patient class
        // ==========================================

        var patientClassCode =
            adt.PV1.PatientClass.Value;

        if (patientClassCode != "I")
        {
            throw new InvalidOperationException(
                "ADT^A01 requires an inpatient patient class (I).");
        }

        // ==========================================
        // 5. Extract assigned location (PV1-3)
        // ==========================================

        var location = adt.PV1.AssignedPatientLocation;

        var assignedLocation = string.Join("^",
            new[]
            {
                location.PointOfCare.Value,
                location.Room.Value,
                location.Bed.Value
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

        if (string.IsNullOrWhiteSpace(assignedLocation))
        {
            throw new InvalidOperationException(
                "Assigned patient location is required.");
        }

        // ==========================================
        // 6. Extract visit number (PV1-19)
        // ==========================================

        var visitNumber =
            adt.PV1.VisitNumber.IDNumber.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
        {
            throw new InvalidOperationException(
                "Visit number is required.");
        }

        // ==========================================
        // 7. Find existing visit for this patient
        // ==========================================

        var existingVisit =
            await _context.PatientVisits.FirstOrDefaultAsync(
                v => v.VisitNumber == visitNumber &&
                     v.Patient.SourcePatientId == patientId,
                cancellationToken);

        if (existingVisit is null)
        {
            throw new InvalidOperationException(
                $"Visit {visitNumber} was not found for patient {patientId}. Register the visit first.");
        }

        // ==========================================
        // 8. Prevent duplicate admission
        // ==========================================

        if (existingVisit.Status == VisitStatus.Admitted)
        {
            throw new InvalidOperationException(
                $"Visit {visitNumber} is already admitted.");
        }

        // ==========================================
        // 9. Extract admission date (PV1-44)
        // ==========================================

        var admissionDateValue =
            adt.PV1.AdmitDateTime.Time.Value;

        string[] dateFormats =
        {
            "yyyyMMddHHmmss",
            "yyyyMMddHHmm",
            "yyyyMMdd"
        };

        if (!DateTime.TryParseExact(
            admissionDateValue,
            dateFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var admissionDate))
        {
            throw new InvalidOperationException(
                "Invalid admission date.");
        }

        // ==========================================
        // 10. Find attending doctor (PV1-7)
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
        // 11. Update existing visit
        // ==========================================

        existingVisit.PatientClass = PatientClass.InPatient;
        existingVisit.Status = VisitStatus.Admitted;
        existingVisit.AssignedLocation = assignedLocation;
        existingVisit.VisitDate = admissionDate;

        if (doctor != null)
        {
            existingVisit.Doctor = doctor;
        }

        // ==========================================
        // 12. Save changes
        // ==========================================

        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"Visit {visitNumber} successfully updated to InPatient/Admitted.");
    }
}
