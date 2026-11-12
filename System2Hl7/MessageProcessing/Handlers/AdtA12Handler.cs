
using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System2Hl7.Data;
using System2Hl7.MessageProcessing.Interfaces;

namespace System2Hl7.Handlers.ADT;

public class AdtA12Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public AdtA12Handler(DataContext context)
    {
        _context = context;
    }

    public string MessageType => "ADT^A12";

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        // 1. Validate message structure.
        if (message is not ADT_A12 adt)
            throw new InvalidOperationException(
                "Invalid ADT A12 message structure.");

        // 2. Extract patient identifier.
        var sourcePatientId =
            adt.PID.GetPatientIdentifierList(0).IDNumber.Value;

        if (string.IsNullOrWhiteSpace(sourcePatientId))
            throw new InvalidOperationException(
                "Patient ID is required.");

        // 3. Extract visit number.
        var visitNumber =
            adt.PV1.VisitNumber.IDNumber.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
            throw new InvalidOperationException(
                "Visit number is required.");

        // 4. Find patient.
        var patient = await _context.Patients
            .FirstOrDefaultAsync(
                p => p.SourcePatientId == sourcePatientId,
                cancellationToken);

        if (patient == null)
            throw new InvalidOperationException(
                "Patient was not found.");

        // 5. Find visit.
        var visit = await _context.PatientVisits
            .FirstOrDefaultAsync(
                v => v.PatientId == patient.PatientId &&
                     v.VisitNumber == visitNumber,
                cancellationToken);

        if (visit == null)
            throw new InvalidOperationException(
                "Visit was not found.");

        // 6. Find the latest transfer that hasn't been cancelled.
        var transfer = await _context.PatientTransfers
            .Where(t =>
                t.PatientVisitId == visit.PatientVisitId &&
                !t.IsCancelled)
            .OrderByDescending(t => t.TransferDate)
            .ThenByDescending(t => t.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (transfer == null)
            throw new InvalidOperationException(
                "No active transfer was found to cancel.");

        // 7. Verify that the visit is still at the transfer destination.
        if (visit.AssignedLocation != transfer.NewLocation)
            throw new InvalidOperationException(
                "The patient's current location does not match the transfer destination.");

        // 8. Restore previous location.
        visit.AssignedLocation = transfer.PreviousLocation;

        // 9. Mark transfer as cancelled.
        transfer.IsCancelled = true;

        // 10. Save changes.
        await _context.SaveChangesAsync(cancellationToken);
    }
}
