
using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System2Hl7.Data;
using System2Hl7.Dto;
using System2Hl7.MessageProcessing.Interfaces;

namespace System2Hl7.Handlers.ADT;

public class AdtA13Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public AdtA13Handler(DataContext context)
    {
        _context = context;
    }

    public string MessageType => "ADT^A13";

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        // 1. Validate message structure.
        if (message is not ADT_A01 adt)
            throw new InvalidOperationException(
                "Invalid ADT A13 message structure.");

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

        // 6. Validate patient class.
        if (visit.PatientClass != PatientClass.InPatient)
            throw new InvalidOperationException(
                "Only inpatient visits can have their discharge cancelled.");

        // 7. Validate visit status.
        if (visit.Status != VisitStatus.Discharged)
            throw new InvalidOperationException(
                "Only discharged visits can have their discharge cancelled.");

        // 8. Restore visit status.
        visit.Status = VisitStatus.Admitted;

        // 9. Save changes.
        await _context.SaveChangesAsync(cancellationToken);
    }
}
