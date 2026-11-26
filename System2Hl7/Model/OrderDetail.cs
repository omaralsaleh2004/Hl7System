
namespace System2Hl7.Model
{
    public class OrderDetail
    {
        public int OrderDetailId { get; set; }

        public int OrderId { get; set; }
        public Order Order { get; set; } = null!;

        public string TestCode { get; set; } = string.Empty;

        public string TestName { get; set; } = string.Empty;

        public string? Instructions { get; set; }
    }
}
