
using GentleShop.Service;
using Microsoft.AspNetCore.Mvc;

namespace GentleShop.Controllers
{
    [Route("chatbot")]
    public class ChatbotController : Controller
    {
        private readonly ChatbotService _chatbotService;

        public ChatbotController(ChatbotService chatbotService)
        {
            _chatbotService = chatbotService;
        }

        [HttpPost("send")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Send([FromForm] string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng nhập nội dung cần tư vấn!"
                });
            }

            var result = await _chatbotService.GetReplyAsync(message);

            return Json(new
            {
                success = true,
                reply = result.Reply,
                products = result.SuggestedProducts.Select(p => new
                {
                    id = p.Id,
                    name = p.Name,
                    slug = p.Slug,
                    thumbnail = p.Thumbnail,
                    price = p.Price,
                    stock = p.Stock,
                    variants = p.Variants.Select(v => new
                    {
                        name = v.Name,
                        price = v.Price,
                        stock = v.Stock
                    })
                })
            });
        }
    }
}
