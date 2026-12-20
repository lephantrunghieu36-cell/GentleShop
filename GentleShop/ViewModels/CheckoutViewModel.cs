using GentleShop.Models;

namespace GentleShop.ViewModels
{
    public class CheckoutViewModel
    {
        public Order Order { get; set; } = new Order();
        public CartModel Cart { get; set; } = new CartModel();
        public List<Voucher> AvailableVouchers { get; set; } = new();
        public decimal DiscountAmount { get; set; }
        public decimal FinalAmount { get; set; }
        public int? SelectedVoucherId { get; set; }
    }
}
