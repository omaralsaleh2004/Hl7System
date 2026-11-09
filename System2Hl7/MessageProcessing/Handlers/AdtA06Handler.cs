using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using System2Hl7.Data;
using System2Hl7.Dto;
using System2Hl7.MessageProcessing.Interfaces;

namespace System2Hl7.Handlers.ADT;

public class AdtA06Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public AdtA06Handler(DataContext context)
    {
        _context = context;
    }

    public string MessageType => "ADT^A06";

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        // 1. Validate message structure.
        if (message is not ADT_A06 adt)
            throw new ArgumentException(
                "Invalid message structure for ADT^A06.");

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

        // 5. Find existing patient visit.
        var visit = await _context.PatientVisits
            .FirstOrDefaultAsync(
                v => v.VisitNumber == visitNumber,
                cancellationToken);

        if (visit == null)
            throw new KeyNotFoundException(
                $"Visit {visitNumber} was not found.");

        // 6. Verify that the visit belongs to the patient.
        if (visit.PatientId != patient.PatientId)
            throw new ArgumentException(
                "This visit does not belong to the specified patient.");

        // 7. Check current visit status.
        if (visit.Status != VisitStatus.Registered)
            throw new ArgumentException(
                "Only registered visits can be changed to inpatient.");

        // 8. Check current patient class.
        if (visit.PatientClass != PatientClass.OutPatient)
            throw new ArgumentException(
                "Only outpatient visits can be changed to inpatient.");

        // 9. Extract new inpatient location.
        var location = adt.PV1.AssignedPatientLocation;

        var departmentCode = location.PointOfCare.Value;
        var roomNumber = location.Room.Value;
        var bedNumber = location.Bed.Value;

        if (string.IsNullOrWhiteSpace(departmentCode))
            throw new ArgumentException("Department code is required.");

        if (string.IsNullOrWhiteSpace(roomNumber))
            throw new ArgumentException("Room number is required.");

        if (string.IsNullOrWhiteSpace(bedNumber))
            throw new ArgumentException("Bed number is required.");

        // 10. Update existing visit.
        visit.PatientClass = PatientClass.InPatient;
        visit.Status = VisitStatus.Admitted;

        visit.AssignedLocation = string.Join(
            "^",
            departmentCode,
            roomNumber,
            bedNumber);

        // 11. Save changes.
        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"Patient {sourcePatientId}, visit {visitNumber} successfully changed to inpatient.");
    }
}