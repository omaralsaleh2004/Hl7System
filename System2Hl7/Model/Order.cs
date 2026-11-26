
using System2Hl7.Dto;

namespace System2Hl7.Model
{
    public class Order
    {
        public int OrderId { get; set; }

        public string SourceOrderId { get; set; } = string.Empty;

        public int PatientVisitId { get; set; }
        public PatientVisit PatientVisit { get; set; } = null!;

        public int? OrderingDoctorId { get; set; }
        public Doctor? OrderingDoctor { get; set; }

        public DateTime OrderDate { get; set; }

        public OrderPriority Priority { get; set; }
            = OrderPriority.Routine;

        public OrderStatus Status { get; set; }
            = OrderStatus.New;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<OrderDetail> OrderDetails { get; set; }
            = new List<OrderDetail>();
    }
}
