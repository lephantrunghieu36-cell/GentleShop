namespace GentleShop.ViewModels
{
    public class CartModel
    {
        public List<CartItemModel> Items { get; set; } = new();

        public decimal TotalAmount => Items.Sum(x => x.Price * x.Quantity);

        public int TotalQuantity => Items.Sum(x => x.Quantity);
    }

    public class CartItemModel
    {
        public int ProductVariantId { get; set; }

        public int ProductId { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public string? Thumbnail { get; set; }

        public string Variant { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public int Quantity { get; set; } = 1;
    }
}