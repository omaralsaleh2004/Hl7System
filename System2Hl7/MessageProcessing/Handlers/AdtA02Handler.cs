using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System2Hl7.Data;
using System2Hl7.Dto;
using System2Hl7.MessageProcessing.Interfaces;
using System2Hl7.Model;

namespace System2Hl7.MessageProcessing.Handlers;

public class AdtA02Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public string MessageType => "ADT^A02";

    public AdtA02Handler(DataContext context)
    {
        _context = context;
    }

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        // 1. Check message type.
        if (message is not ADT_A02 adt)
        {
            throw new ArgumentException(
                "Expected ADT_A02 message.");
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
                $"Patient with ID {patientId} was not found.");
        }

        // ==========================================
        // 4. Extract transfer information (PV1)
        // ==========================================

        // PV1-19: Visit Number
        var visitNumber =
            adt.PV1.VisitNumber.IDNumber.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
        {
            throw new InvalidOperationException(
                "Visit number is required.");
        }

        // PV1-3: Assigned Patient Location (NEW LOCATION)
        var location = adt.PV1.AssignedPatientLocation;

        var newLocation = string.Join("^",
            new[]
            {
                location.PointOfCare.Value,
                location.Room.Value,
                location.Bed.Value
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

        if (string.IsNullOrWhiteSpace(newLocation))
        {
            throw new InvalidOperationException(
                "New patient location is required.");
        }

        // ==========================================
        // 5. Find existing patient visit
        // ==========================================

        var visit =
            await _context.PatientVisits.FirstOrDefaultAsync(
                v => v.VisitNumber == visitNumber,
                cancellationToken);

        if (visit is null)
        {
            throw new InvalidOperationException(
                $"Visit {visitNumber} was not found.");
        }

        // ==========================================
        // 6. Verify visit belongs to this patient
        // ==========================================

        if (visit.PatientId != patient.PatientId)
        {
            throw new InvalidOperationException(
                "This visit does not belong to the specified patient.");
        }

        // ==========================================
        // 7. Check visit status
        // ==========================================

        if (visit.Status != VisitStatus.Admitted)
        {
            throw new InvalidOperationException(
                "Only admitted patients can be transferred.");
        }

        // ==========================================
        // 8. Check whether location is different
        // ==========================================

        var previousLocation = visit.AssignedLocation;

        if (string.Equals(
            previousLocation,
            newLocation,
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Patient is already assigned to this location.");
        }

        // ==========================================
        // 9. Extract transfer date
        // ==========================================

        var transferDateValue =
            adt.EVN.RecordedDateTime.Time.Value;

        if (!DateTime.TryParseExact(
            transferDateValue,
            "yyyyMMddHHmmss",
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None,
            out var transferDate))
        {
            throw new InvalidOperationException(
                "Invalid transfer date.");
        }

        // ==========================================
        // 10. Update location and save history
        // ==========================================

        var transfer = new PatientTransfer
        {
            PatientVisit = visit,
            PreviousLocation = previousLocation,
            NewLocation = newLocation,
            TransferDate = transferDate
        };

        visit.AssignedLocation = newLocation;

        _context.PatientTransfers.Add(transfer);

        // ==========================================
        // 11. Save everything
        // ==========================================

        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"Patient {patientId} transferred from " +
            $"{previousLocation} to {newLocation}.");
    }
}