
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GentleShop.Data;
using GentleShop.Models;
using GentleShop.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace GentleShop.Service
{
    public class ChatbotService
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;

        public ChatbotService(
            ApplicationDbContext context,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        public async Task<ChatbotReplyVM> GetReplyAsync(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return new ChatbotReplyVM
                {
                    Reply = "Bạn hãy nhập tên sản phẩm hoặc nhu cầu cần tư vấn nhé."
                };
            }

            var text = message.Trim();
            var normalizedText = RemoveVietnameseAccents(text.ToLowerInvariant());
            var maxPrice = ExtractBudget(normalizedText);

            var productsQuery = _context.Products
                .AsNoTracking()
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Include(p => p.ProductVariants)
                .Where(p => p.Status == "active")
                .Where(p => p.ProductVariants.Any(v => v.Status == "available"));

            var products = await productsQuery.ToListAsync();

            var matchedProducts = products
                .Where(p => MatchesProduct(p, normalizedText))
                .ToList();

            if (matchedProducts.Count == 0)
            {
                var keywords = normalizedText
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(x => x.Length >= 3)
                    .ToList();

                matchedProducts = products
                    .Where(p =>
                    {
                        var productText = RemoveVietnameseAccents(
                            $"{p.Name} {p.Brand?.Name} {p.Category?.Name}".ToLowerInvariant());

                        return keywords.Any(k => productText.Contains(k));
                    })
                    .ToList();
            }

            if (matchedProducts.Count == 0 && IsProductQuestion(normalizedText))
            {
                matchedProducts = products
                    .Where(p => p.IsFeatured || p.IsNew)
                    .ToList();
            }

            var productResults = matchedProducts
                .Select(p => CreateProductResult(p))
                .Where(p => p.Stock > 0)
                .ToList();

            var suitableProducts = productResults.AsEnumerable();
            var upsellProducts = new List<ChatbotProductVM>();

            if (maxPrice.HasValue)
            {
                suitableProducts = productResults
                    .Where(p => p.Price <= maxPrice.Value);

                upsellProducts = productResults
                    .Where(p => p.Price > maxPrice.Value &&
                                p.Price <= maxPrice.Value * 1.25m)
                    .OrderBy(p => p.Price)
                    .Take(2)
                    .ToList();
            }

            var finalProducts = suitableProducts
                .OrderByDescending(p => p.Stock)
                .ThenBy(p => p.Price)
                .Take(3)
                .ToList();

            var productContext = BuildProductContext(
                finalProducts,
                upsellProducts,
                maxPrice);

            var reply = await GenerateAiReplyAsync(text, productContext);

            if (string.IsNullOrWhiteSpace(reply))
            {
                reply = BuildFallbackReply(finalProducts, upsellProducts, maxPrice);
            }

            return new ChatbotReplyVM
            {
                Reply = reply,
                SuggestedProducts = finalProducts
                    .Concat(upsellProducts)
                    .GroupBy(p => p.Id)
                    .Select(g => g.First())
                    .ToList()
            };
        }

        private static ChatbotProductVM CreateProductResult(Product product)
        {
            var variants = product.ProductVariants
                .Where(v => v.Status == "available")
                .GroupBy(v => string.IsNullOrWhiteSpace(v.Variant)
                    ? "Phiên bản tiêu chuẩn"
                    : v.Variant.Trim())
                .Select(g => new ChatbotVariantVM
                {
                    Name = g.Key,
                    Stock = g.Count(),
                    Price = g.Min(v => v.SalePrice)
                })
                .OrderBy(v => v.Price)
                .ToList();

            return new ChatbotProductVM
            {
                Id = product.Id,
                Name = product.Name,
                Slug = product.Slug ?? string.Empty,
                Brand = product.Brand?.Name ?? string.Empty,
                Category = product.Category?.Name ?? string.Empty,
                Thumbnail = product.Thumbnail,
                Price = variants.Count > 0 ? variants.Min(v => v.Price) : 0,
                Stock = variants.Sum(v => v.Stock),
                Variants = variants,
                ShortDescription = product.ShortDescription ?? string.Empty
            };
        }

        private static bool MatchesProduct(Product product, string text)
        {
            var productName = RemoveVietnameseAccents(
                product.Name.ToLowerInvariant());

            var brandName = RemoveVietnameseAccents(
                product.Brand?.Name.ToLowerInvariant() ?? "");

            var categoryName = RemoveVietnameseAccents(
                product.Category?.Name.ToLowerInvariant() ?? "");

            var categoryKeywords = new Dictionary<string, string[]>
            {
                ["laptop"] = ["laptop", "macbook", "may tinh xach tay"],
                ["macbook"] = ["macbook"],
                ["gaming"] = ["gaming", "choi game"],
                ["van phong"] = ["van phong", "office"],
                ["man hinh"] = ["man hinh"],
                ["chuot"] = ["chuot"],
                ["ban phim"] = ["ban phim", "keyboard"],
                ["tai nghe"] = ["tai nghe", "headphone"]
            };

            var hasCategoryMatch = categoryKeywords.Any(item =>
                text.Contains(item.Key) &&
                (categoryName.Contains(item.Key) ||
                 item.Value.Any(keyword => productName.Contains(keyword))));

            var hasNameMatch = productName
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(word => word.Length >= 3 && text.Contains(word));

            var hasBrandMatch = !string.IsNullOrWhiteSpace(brandName) &&
                                text.Contains(brandName);

            return hasCategoryMatch || hasNameMatch || hasBrandMatch;
        }

        private static decimal? ExtractBudget(string text)
        {
            var matches = Regex.Matches(
                text,
                @"(\d+(?:[.,]\d+)?)\s*(triệu|trieu|tr|nghìn|nghin|ngàn|ngan|k)\b",
                RegexOptions.IgnoreCase);

            foreach (Match match in matches)
            {
                var numberText = match.Groups[1].Value.Replace(',', '.');

                if (!decimal.TryParse(
                    numberText,
                    NumberStyles.Any,
                    CultureInfo.InvariantCulture,
                    out var value))
                {
                    continue;
                }

                var unit = match.Groups[2].Value;

                if (unit is "triệu" or "trieu" or "tr")
                    return value * 1_000_000m;

                return value * 1_000m;
            }

            var vndMatch = Regex.Match(
                text,
                @"(\d{1,3}(?:\.\d{3})+|\d{5,})\s*(đ|dong|vnd)\b",
                RegexOptions.IgnoreCase);

            if (vndMatch.Success)
            {
                var number = vndMatch.Groups[1].Value.Replace(".", "");

                if (decimal.TryParse(number, out var value))
                    return value;
            }

            return null;
        }

        private static string BuildProductContext(
            List<ChatbotProductVM> suitableProducts,
            List<ChatbotProductVM> upsellProducts,
            decimal? maxPrice)
        {
            var builder = new StringBuilder();

            if (maxPrice.HasValue)
            {
                builder.AppendLine(
                    $"Ngân sách khách hàng: {FormatPrice(maxPrice.Value)}");
            }

            builder.AppendLine();
            builder.AppendLine("SẢN PHẨM PHÙ HỢP:");

            if (suitableProducts.Count == 0)
            {
                builder.AppendLine("Không tìm thấy sản phẩm phù hợp trong dữ liệu hiện tại.");
            }

            foreach (var product in suitableProducts)
            {
                AppendProduct(builder, product);
            }

            builder.AppendLine();
            builder.AppendLine("SẢN PHẨM CÓ THỂ THAM KHẢO THÊM:");

            if (upsellProducts.Count == 0)
            {
                builder.AppendLine("Không có sản phẩm nâng ngân sách phù hợp.");
            }

            foreach (var product in upsellProducts)
            {
                AppendProduct(builder, product);
            }

            return builder.ToString();
        }

        private static void AppendProduct(
            StringBuilder builder,
            ChatbotProductVM product)
        {
            builder.AppendLine($"Tên: {product.Name}");
            builder.AppendLine($"Thương hiệu: {product.Brand}");
            builder.AppendLine($"Danh mục: {product.Category}");
            builder.AppendLine($"Giá từ: {FormatPrice(product.Price)}");
            builder.AppendLine($"Tổng tồn kho: {product.Stock}");
            builder.AppendLine($"Mô tả: {product.ShortDescription}");
            builder.AppendLine($"Đường dẫn: /Product/Details/{product.Id}");

            foreach (var variant in product.Variants)
            {
                builder.AppendLine(
                    $"- {variant.Name}: còn {variant.Stock}, giá {FormatPrice(variant.Price)}");
            }

            builder.AppendLine();
        }

        private async Task<string?> GenerateAiReplyAsync(
            string message,
            string productContext)
        {
            var apiKey = _configuration["Groq:ApiKey"];

            if (string.IsNullOrWhiteSpace(apiKey))
                return null;

            var model = _configuration["Groq:Model"]
                        ?? "openai/gpt-oss-20b";

            var apiUrl = _configuration["Groq:Url"]
                         ?? "https://api.groq.com/openai/v1";

            var systemPrompt = $"""
                Bạn là nhân viên tư vấn bán hàng của GentleShop.

                Hãy trả lời bằng tiếng Việt tự nhiên, ngắn gọn, thân thiện.
                Chỉ sử dụng thông tin sản phẩm trong dữ liệu được cung cấp.
                Không tự tạo tên sản phẩm, giá bán, cấu hình hoặc số lượng tồn kho.
                Khi khách hỏi còn hàng, phải dựa vào số lượng tồn kho được cung cấp.
                Phân biệt rõ giá của từng phiên bản nếu có nhiều phiên bản.
                Nếu không có sản phẩm phù hợp, hãy nói rõ và có thể gợi ý sản phẩm tham khảo.
                Không khẳng định sản phẩm còn hàng nếu dữ liệu không có.
                Không cần dùng quá nhiều biểu tượng hoặc lời chào trong mỗi câu trả lời.
                Cuối câu trả lời có thể thêm lời cảm ơn ngắn gọn.

                DỮ LIỆU SẢN PHẨM GENTLESHOP:
                {productContext}
                """;

            var payload = new
            {
                model,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = message }
                },
                temperature = 0.5,
                max_tokens = 600
            };

            try
            {
                var client = _httpClientFactory.CreateClient();
                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", apiKey);

                var response = await client.PostAsJsonAsync(
                    $"{apiUrl.TrimEnd('/')}/chat/completions",
                    payload);

                if (!response.IsSuccessStatusCode)
                    return null;

                var result = await response.Content.ReadFromJsonAsync<GroqResponse>();

                return result?.Choices?.FirstOrDefault()?.Message?.Content;
            }
            catch
            {
                return null;
            }
        }

        private static string BuildFallbackReply(
            List<ChatbotProductVM> products,
            List<ChatbotProductVM> upsellProducts,
            decimal? maxPrice)
        {
            if (products.Count == 0)
            {
                var message = maxPrice.HasValue
                    ? $"Hiện tại GentleShop chưa tìm thấy sản phẩm phù hợp trong mức ngân sách {FormatPrice(maxPrice.Value)}."
                    : "Hiện tại GentleShop chưa tìm thấy sản phẩm phù hợp với yêu cầu của bạn.";

                if (upsellProducts.Count > 0)
                {
                    message += "\nBạn có thể tham khảo thêm:\n";
                    message += string.Join("\n", upsellProducts.Select(
                        p => $"- {p.Name}: từ {FormatPrice(p.Price)}, còn {p.Stock} máy."));
                }

                return message;
            }

            var reply = "Mình tìm thấy một số sản phẩm phù hợp:\n";

            reply += string.Join("\n", products.Select(
                p => $"- {p.Name}: từ {FormatPrice(p.Price)}, còn {p.Stock} máy."));

            if (upsellProducts.Count > 0)
            {
                reply += "\n\nBạn có thể tham khảo thêm:\n";
                reply += string.Join("\n", upsellProducts.Select(
                    p => $"- {p.Name}: từ {FormatPrice(p.Price)}, còn {p.Stock} máy."));
            }

            return reply;
        }

        private static bool IsProductQuestion(string text)
        {
            string[] keywords =
            [
                "san pham", "ban chay", "noi bat", "tu van",
                "laptop", "may tinh", "phu kien", "con hang",
                "ton kho", "gia bao nhieu", "bao nhieu tien"
            ];

            return keywords.Any(text.Contains);
        }

        private static string FormatPrice(decimal price)
        {
            return price.ToString("N0", new CultureInfo("vi-VN")) + "đ";
        }

        private static string RemoveVietnameseAccents(string text)
        {
            var normalized = text.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder();

            foreach (var character in normalized)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(character);

                if (category != UnicodeCategory.NonSpacingMark)
                    builder.Append(character);
            }

            return builder.ToString()
                .Replace('đ', 'd')
                .Replace('Đ', 'D')
                .Normalize(NormalizationForm.FormC);
        }

        private class GroqResponse
        {
            public List<GroqChoice>? Choices { get; set; }
        }

        private class GroqChoice
        {
            public GroqMessage? Message { get; set; }
        }

        private class GroqMessage
        {
            public string? Content { get; set; }
        }
    }
}
