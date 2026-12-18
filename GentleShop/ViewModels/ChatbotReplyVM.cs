namespace GentleShop.Models.ViewModels
{
    public class ChatbotReplyVM
    {
        public string Reply { get; set; } = string.Empty;
        public List<ChatbotProductVM> SuggestedProducts { get; set; } = new();
    }

    public class ChatbotProductVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? Thumbnail { get; set; }
        public string ShortDescription { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Stock { get; set; }
        public List<ChatbotVariantVM> Variants { get; set; } = new();
    }

    public class ChatbotVariantVM
    {
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Stock { get; set; }
    }
}
