using GentleShop.Models;

namespace GentleShop.ViewModels
{
    public class CheckoutViewModel
    {
        public Order Order { get; set; } = new Order();

        public CartModel Cart { get; set; } = new CartModel();
    }
}
