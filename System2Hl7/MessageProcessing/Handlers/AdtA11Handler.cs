using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System2Hl7.Data;
using System2Hl7.Dto;
using System2Hl7.MessageProcessing.Interfaces;

namespace System2Hl7.Handlers.ADT;

public class AdtA11Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public AdtA11Handler(DataContext context)
    {
        _context = context;
    }

    public string MessageType => "ADT^A11";

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        // 1. Validate message structure.
        if (message is not ADT_A09 adt)
            throw new ArgumentException(
                "Invalid message structure for ADT^A11.");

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

        // 4. Extract visit number.
        var visitNumber = adt.PV1.VisitNumber.IDNumber.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
            throw new ArgumentException("Visit number is required.");

        // 5. Find the existing visit belonging to this patient.
        var visit = await _context.PatientVisits
            .FirstOrDefaultAsync(
                v => v.PatientId == patient.PatientId &&
                     v.VisitNumber == visitNumber,
                cancellationToken);

        if (visit == null)
            throw new KeyNotFoundException(
                $"Visit {visitNumber} was not found for patient {sourcePatientId}.");

        // 6. Verify that the visit is currently admitted.
        if (visit.PatientClass != PatientClass.InPatient ||
            visit.Status != VisitStatus.Admitted)
        {
            throw new InvalidOperationException(
                "Only admitted visits can have their admission cancelled.");
        }

        // 7. Reverse the admission.
        visit.PatientClass = PatientClass.OutPatient;
        visit.Status = VisitStatus.Registered;

        // 8. Save changes.
        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"Admission for visit {visitNumber} of patient {sourcePatientId} cancelled successfully.");
    }
}