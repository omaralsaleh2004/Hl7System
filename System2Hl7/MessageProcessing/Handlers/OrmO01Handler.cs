
using Microsoft.EntityFrameworkCore;
using NHapi.Base.Model;
using NHapi.Model.V251.Message;
using NHapi.Model.V251.Segment;
using System.Globalization;
using System2Hl7.Data;
using System2Hl7.Dto;
using System2Hl7.MessageProcessing.Interfaces;
using System2Hl7.Model;

namespace System2Hl7.MessageProcessing.Handlers;

public class OrmO01Handler : IHl7MessageHandler
{
    private readonly DataContext _context;

    public string MessageType => "ORM^O01";

    public OrmO01Handler(DataContext context)
    {
        _context = context;
    }

    public async Task HandleAsync(
        IMessage message,
        CancellationToken cancellationToken)
    {
        if (message is not ORM_O01 orm)
        {
            throw new ArgumentException(
                "Expected ORM_O01 message.");
        }

        if (orm.ORDERRepetitionsUsed == 0)
        {
            throw new InvalidOperationException(
                "At least one ORDER group is required.");
        }

        var firstOrderGroup = orm.GetORDER(0);
        var firstOrc = firstOrderGroup.ORC;

        var orderControl = firstOrc.OrderControl.Value;

        switch (orderControl)
        {
            case "CA":
                await CancelOrderAsync(
                    firstOrc,
                    cancellationToken);
                return;

            case "NW":
                await CreateNewOrderAsync(
                    orm,
                    firstOrc,
                    cancellationToken);
                return;

            case "DC":
                await DiscontinueOrderAsync(
                    firstOrc,
                    cancellationToken);
                return;

            case "XO":
                await ChangeOrderAsync(
                    orm,
                    cancellationToken);
                return;

            default:
                throw new InvalidOperationException(
                    $"Unsupported order control: {orderControl}");
        }
    }

    // ==========================================
    // NW - Create New Order
    // ==========================================
    private async Task CreateNewOrderAsync(
        ORM_O01 orm,
        ORC firstOrc,
        CancellationToken cancellationToken)
    {
        // 1. Extract patient ID.
        var patientId =
            orm.PATIENT.PID
                .GetPatientIdentifierList(0)
                .IDNumber.Value;

        if (string.IsNullOrWhiteSpace(patientId))
        {
            throw new InvalidOperationException(
                "Patient ID is required.");
        }

        // 2. Find existing patient.
        var patient = await _context.Patients
            .FirstOrDefaultAsync(
                p => p.SourcePatientId == patientId,
                cancellationToken);

        if (patient is null)
        {
            throw new InvalidOperationException(
                $"Patient {patientId} was not found.");
        }

        // 3. Extract visit number.
        var visitNumber =
            orm.PATIENT.PATIENT_VISIT.PV1
                .VisitNumber.IDNumber.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
        {
            throw new InvalidOperationException(
                "Visit number is required.");
        }

        // 4. Find existing visit.
        var visit = await _context.PatientVisits
            .FirstOrDefaultAsync(
                v => v.VisitNumber == visitNumber,
                cancellationToken);

        if (visit is null)
        {
            throw new InvalidOperationException(
                $"Visit {visitNumber} was not found.");
        }

        // 5. Verify visit ownership.
        if (visit.PatientId != patient.PatientId)
        {
            throw new InvalidOperationException(
                "This visit does not belong to the specified patient.");
        }

        // 6. Extract source order ID.
        var sourceOrderId =
            firstOrc.PlacerOrderNumber.EntityIdentifier.Value;

        if (string.IsNullOrWhiteSpace(sourceOrderId))
        {
            throw new InvalidOperationException(
                "Source order ID is required.");
        }

        // 7. Prevent duplicate orders.
        var existingOrder = await _context.Orders
            .AnyAsync(
                o => o.SourceOrderId == sourceOrderId,
                cancellationToken);

        if (existingOrder)
        {
            throw new InvalidOperationException(
                $"Order {sourceOrderId} already exists.");
        }

        // 8. Extract order date from ORC-9.
        var orderDateValue =
            firstOrc.DateTimeOfTransaction.Time.Value;

        if (!DateTime.TryParseExact(
            orderDateValue,
            "yyyyMMddHHmmss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var orderDate))
        {
            throw new InvalidOperationException(
                "Invalid order date.");
        }

        // 9. Extract priority from ORC-7.
        var priorityCode =
            firstOrc.GetQuantityTiming(0).Priority.Value;

        var priority = priorityCode switch
        {
            "R" => OrderPriority.Routine,
            "U" => OrderPriority.Urgent,
            "S" => OrderPriority.Stat,
            _ => throw new InvalidOperationException(
                $"Unsupported order priority: {priorityCode}")
        };

        // 10. Extract ordering doctor from ORC-12.
        var doctorExternalId =
            firstOrc.GetOrderingProvider(0).IDNumber.Value;

        var doctor = await _context.Doctors
            .FirstOrDefaultAsync(
                d => d.ExternalDoctorId == doctorExternalId,
                cancellationToken);

        if (doctor is null)
        {
            throw new InvalidOperationException(
                $"Ordering doctor '{doctorExternalId}' was not found.");
        }

        // 11. Create one logical order.
        var order = new Order
        {
            SourceOrderId = sourceOrderId,
            PatientVisitId = visit.PatientVisitId,
            OrderingDoctorId = doctor.DoctorId,
            OrderDate = orderDate,
            Priority = priority,
            Status = OrderStatus.New,
            CreatedAt = DateTime.UtcNow
        };

        // 12. Extract OBR from each ORDER group.
        for (var i = 0; i < orm.ORDERRepetitionsUsed; i++)
        {
            var currentOrder = orm.GetORDER(i);
            var currentOrc = currentOrder.ORC;
            var obr = currentOrder.ORDER_DETAIL.OBR;

            // Ensure all groups belong to the same logical order.
            var currentSourceOrderId =
                currentOrc.PlacerOrderNumber.EntityIdentifier.Value;

            if (currentSourceOrderId != sourceOrderId)
            {
                throw new InvalidOperationException(
                    $"Inconsistent order ID in ORDER group {i + 1}.");
            }

            // Ensure the ordering provider is consistent.
            var currentDoctorId =
                currentOrc.GetOrderingProvider(0).IDNumber.Value;

            if (currentDoctorId != doctorExternalId)
            {
                throw new InvalidOperationException(
                    $"Inconsistent ordering doctor in ORDER group {i + 1}.");
            }

            var obrTestCode =
                obr.UniversalServiceIdentifier.Identifier.Value;

            var obrTestName =
                obr.UniversalServiceIdentifier.Text.Value;

            var instructions =
                obr.RelevantClinicalInformation.Value;

            if (string.IsNullOrWhiteSpace(obrTestCode))
            {
                throw new InvalidOperationException(
                    $"Test code is missing in ORDER group {i + 1}.");
            }

            if (string.IsNullOrWhiteSpace(obrTestName))
            {
                throw new InvalidOperationException(
                    $"Test name is missing in ORDER group {i + 1}.");
            }

            order.OrderDetails.Add(new OrderDetail
            {
                TestCode = obrTestCode,
                TestName = obrTestName,
                Instructions = string.IsNullOrWhiteSpace(instructions)
                    ? null
                    : instructions
            });
        }

        if (order.OrderDetails.Count == 0)
        {
            throw new InvalidOperationException(
                "At least one order detail is required.");
        }

        // 13. Save order and details.
        _context.Orders.Add(order);

        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"ORM order {sourceOrderId} saved successfully.");

        Console.WriteLine(
            $"Patient: {patientId}, Visit: {visitNumber}");

        Console.WriteLine(
            $"Ordering doctor: {doctorExternalId}");

        Console.WriteLine(
            $"Order details saved: {order.OrderDetails.Count}");
    }

    // ==========================================
    // CA - Cancel Existing Order
    // ==========================================
    private async Task CancelOrderAsync(
        ORC orc,
        CancellationToken cancellationToken)
    {
        var sourceOrderId =
            orc.PlacerOrderNumber.EntityIdentifier.Value;

        if (string.IsNullOrWhiteSpace(sourceOrderId))
        {
            throw new InvalidOperationException(
                "Source order ID is required for cancellation.");
        }

        var order = await _context.Orders
            .FirstOrDefaultAsync(
                o => o.SourceOrderId == sourceOrderId,
                cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException(
                $"Order {sourceOrderId} was not found.");
        }

        if (order.Status == OrderStatus.Completed)
        {
            throw new InvalidOperationException(
                $"Completed order {sourceOrderId} cannot be cancelled.");
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            throw new InvalidOperationException(
                $"Order {sourceOrderId} is already cancelled.");
        }

        order.Status = OrderStatus.Cancelled;

        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"ORM order {sourceOrderId} cancelled successfully.");
    }

    // ==========================================
    // DC - Discontinue Existing Order
    // ==========================================
    private async Task DiscontinueOrderAsync(
        ORC orc,
        CancellationToken cancellationToken)
    {
        var sourceOrderId =
            orc.PlacerOrderNumber.EntityIdentifier.Value;

        if (string.IsNullOrWhiteSpace(sourceOrderId))
        {
            throw new InvalidOperationException(
                "Source order ID is required for discontinuation.");
        }

        var order = await _context.Orders
            .FirstOrDefaultAsync(
                o => o.SourceOrderId == sourceOrderId,
                cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException(
                $"Order {sourceOrderId} was not found.");
        }

        if (order.Status == OrderStatus.Completed)
        {
            throw new InvalidOperationException(
                $"Completed order {sourceOrderId} cannot be discontinued.");
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            throw new InvalidOperationException(
                $"Cancelled order {sourceOrderId} cannot be discontinued.");
        }

        if (order.Status == OrderStatus.Discontinued)
        {
            throw new InvalidOperationException(
                $"Order {sourceOrderId} is already discontinued.");
        }

        order.Status = OrderStatus.Discontinued;

        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"ORM order {sourceOrderId} discontinued successfully.");
    }

    // ==========================================
    // XO - Change Existing Order
    // ==========================================
    private async Task ChangeOrderAsync(
        ORM_O01 orm,
        CancellationToken cancellationToken)
    {
        var firstOrderGroup = orm.GetORDER(0);
        var firstOrc = firstOrderGroup.ORC;

        // 1. Extract source order ID.
        var sourceOrderId =
            firstOrc.PlacerOrderNumber.EntityIdentifier.Value;

        if (string.IsNullOrWhiteSpace(sourceOrderId))
        {
            throw new InvalidOperationException(
                "Source order ID is required.");
        }

        // 2. Find existing order and details.
        var order = await _context.Orders
            .Include(o => o.OrderDetails)
            .FirstOrDefaultAsync(
                o => o.SourceOrderId == sourceOrderId,
                cancellationToken);

        if (order == null)
        {
            throw new InvalidOperationException(
                $"Order '{sourceOrderId}' was not found.");
        }

        // 3. Validate current order status.
        if (order.Status == OrderStatus.Completed ||
            order.Status == OrderStatus.Cancelled ||
            order.Status == OrderStatus.Discontinued)
        {
            throw new InvalidOperationException(
                $"Cannot change an order with status {order.Status}.");
        }

        // 4. Extract patient ID.
        var patientId =
            orm.PATIENT.PID
                .GetPatientIdentifierList(0)
                .IDNumber.Value;

        if (string.IsNullOrWhiteSpace(patientId))
        {
            throw new InvalidOperationException(
                "Patient ID is required.");
        }

        // 5. Extract visit number.
        var visitNumber =
            orm.PATIENT.PATIENT_VISIT.PV1
                .VisitNumber.IDNumber.Value;

        if (string.IsNullOrWhiteSpace(visitNumber))
        {
            throw new InvalidOperationException(
                "Visit number is required.");
        }

        // 6. Find patient.
        var patient = await _context.Patients
            .FirstOrDefaultAsync(
                p => p.SourcePatientId == patientId,
                cancellationToken);

        if (patient == null)
        {
            throw new InvalidOperationException(
                $"Patient '{patientId}' was not found.");
        }

        // 7. Find visit.
        var visit = await _context.PatientVisits
            .FirstOrDefaultAsync(
                v => v.VisitNumber == visitNumber,
                cancellationToken);

        if (visit == null)
        {
            throw new InvalidOperationException(
                $"Visit '{visitNumber}' was not found.");
        }

        // 8. Verify visit ownership.
        if (visit.PatientId != patient.PatientId)
        {
            throw new InvalidOperationException(
                "This visit does not belong to the specified patient.");
        }

        // 9. Verify that the visit belongs to this order.
        if (order.PatientVisitId != visit.PatientVisitId)
        {
            throw new InvalidOperationException(
                "The specified visit does not belong to this order.");
        }

        // 10. Update priority from ORC-7.
        var priorityCode =
            firstOrc.GetQuantityTiming(0).Priority.Value;

        order.Priority = priorityCode switch
        {
            "R" => OrderPriority.Routine,
            "U" => OrderPriority.Urgent,
            "S" => OrderPriority.Stat,
            _ => throw new InvalidOperationException(
                $"Unsupported order priority: {priorityCode}")
        };

        // 11. Update ordering doctor from ORC-12.
        var doctorExternalId =
            firstOrc.GetOrderingProvider(0).IDNumber.Value;

        if (string.IsNullOrWhiteSpace(doctorExternalId))
        {
            throw new InvalidOperationException(
                "Ordering doctor ID is required.");
        }

        var doctor = await _context.Doctors
            .FirstOrDefaultAsync(
                d => d.ExternalDoctorId == doctorExternalId,
                cancellationToken);

        if (doctor == null)
        {
            throw new InvalidOperationException(
                $"Doctor '{doctorExternalId}' was not found.");
        }

        order.OrderingDoctorId = doctor.DoctorId;

        // 12. Validate and collect replacement order details.
        var newDetails = new List<OrderDetail>();

        for (var i = 0; i < orm.ORDERRepetitionsUsed; i++)
        {
            var orderGroup = orm.GetORDER(i);
            var currentOrc = orderGroup.ORC;
            var obr = orderGroup.ORDER_DETAIL.OBR;

            // Ensure all ORDER groups refer to the same order.
            var currentSourceOrderId =
                currentOrc.PlacerOrderNumber.EntityIdentifier.Value;

            if (currentSourceOrderId != sourceOrderId)
            {
                throw new InvalidOperationException(
                    $"Inconsistent order ID in ORDER group {i + 1}.");
            }

            // Ensure all groups have the same order control.
            if (currentOrc.OrderControl.Value != "XO")
            {
                throw new InvalidOperationException(
                    $"Invalid order control in ORDER group {i + 1}.");
            }

            var testCode =
                obr.UniversalServiceIdentifier.Identifier.Value;

            var testName =
                obr.UniversalServiceIdentifier.Text.Value;

            var instructions =
                obr.RelevantClinicalInformation.Value;

            if (string.IsNullOrWhiteSpace(testCode))
            {
                throw new InvalidOperationException(
                    $"Test code is missing in ORDER group {i + 1}.");
            }

            if (string.IsNullOrWhiteSpace(testName))
            {
                throw new InvalidOperationException(
                    $"Test name is missing in ORDER group {i + 1}.");
            }

            newDetails.Add(new OrderDetail
            {
                TestCode = testCode,
                TestName = testName,
                Instructions = string.IsNullOrWhiteSpace(instructions)
                    ? null
                    : instructions
            });
        }

        if (newDetails.Count == 0)
        {
            throw new InvalidOperationException(
                "At least one order detail is required.");
        }

        // 13. Replace existing order details.
        _context.OrderDetails.RemoveRange(order.OrderDetails);

        order.OrderDetails.Clear();

        foreach (var detail in newDetails)
        {
            order.OrderDetails.Add(detail);
        }

        // 14. Save changes.
        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine(
            $"ORM order {sourceOrderId} changed successfully.");

        Console.WriteLine(
            $"Patient: {patientId}, Visit: {visitNumber}");

        Console.WriteLine(
            $"Ordering doctor: {doctorExternalId}");

        Console.WriteLine(
            $"Updated order details: {order.OrderDetails.Count}");
    }
}
