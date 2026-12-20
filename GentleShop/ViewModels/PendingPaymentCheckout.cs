
namespace GentleShop.ViewModels
{
    public class PendingPaymentCheckout
    {
        public string OrderCode { get; set; } = string.Empty;
        public int CustomerId { get; set; }

        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Note { get; set; }

        public decimal TotalPrice { get; set; }

        public string PaymentMethod { get; set; } = string.Empty;
        public int? VoucherId { get; set; }

        public List<PendingPaymentItem> Items { get; set; } = new();
    }

    public class PendingPaymentItem
    {
        public int ProductVariantId { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
    }
}
