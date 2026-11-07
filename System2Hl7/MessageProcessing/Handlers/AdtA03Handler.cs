using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System.Globalization;
using System2Hl7.Data;
using System2Hl7.Dto;
using System2Hl7.MessageProcessing.Interfaces;

namespace System2Hl7.MessageProcessing.Handlers;

public class AdtA03Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public AdtA03Handler(DataContext context)
    {
        _context = context;
    }

    public string MessageType => "ADT^A03";

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        // 1. Check message type
        if (message is not ADT_A03 adt)
        {
            throw new ArgumentException("Expected ADT_A03 message.");
        }

        // 2. Extract Patient ID
        var sourcePatientId =
            adt.PID.GetPatientIdentifierList(0)?.IDNumber?.Value;

        if (string.IsNullOrWhiteSpace(sourcePatientId))
        {
            throw new ArgumentException("Patient ID is required.");
        }

        // 3. Extract Visit Number
        var visitNumber =
            adt.PV1.VisitNumber?.IDNumber?.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
        {
            throw new ArgumentException("Visit number is required.");
        }

        // 4. Extract Discharge Date
        var dischargeDateValue =
            adt.EVN.RecordedDateTime?.Time?.Value;

        if (string.IsNullOrWhiteSpace(dischargeDateValue))
        {
            throw new ArgumentException("Discharge date is required.");
        }

        var formats = new[]
        {
            "yyyyMMddHHmmss",
            "yyyyMMddHHmm",
            "yyyyMMdd"
        };

        if (!DateTime.TryParseExact(
            dischargeDateValue,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var dischargeDate))
        {
            throw new ArgumentException("Invalid discharge date format.");
        }

        // 5. Find existing patient
        var patient = await _context.Patients
            .FirstOrDefaultAsync(
                p => p.SourcePatientId == sourcePatientId,
                cancellationToken);

        if (patient == null)
        {
            throw new ArgumentException("Patient does not exist.");
        }

        // 6. Find existing visit
        var visit = await _context.PatientVisits
            .FirstOrDefaultAsync(
                v => v.VisitNumber == visitNumber,
                cancellationToken);

        if (visit == null)
        {
            throw new ArgumentException("Visit does not exist.");
        }

        // 7. Verify visit belongs to this patient
        if (visit.PatientId != patient.PatientId)
        {
            throw new ArgumentException(
                "This visit does not belong to the specified patient.");
        }

        // 8. Check visit status
        if (visit.Status != VisitStatus.Admitted)
        {
            throw new ArgumentException(
                "Only admitted visits can be discharged.");
        }

        // 9. Check patient class
        if (visit.PatientClass != PatientClass.InPatient)
        {
            throw new ArgumentException(
                "Only inpatient visits can be discharged using ADT^A03.");
        }

        // 10. Update visit
        visit.Status = VisitStatus.Discharged;

        // 11. Save changes
        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine("========== A03 DISCHARGE ==========");
        Console.WriteLine($"Patient ID: {sourcePatientId}");
        Console.WriteLine($"Visit Number: {visitNumber}");
        Console.WriteLine($"Discharge Date: {dischargeDate}");
        Console.WriteLine($"New Status: {visit.Status}");
        Console.WriteLine("===================================");
    }
}