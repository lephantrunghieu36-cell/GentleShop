using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GentleShop.Controllers
{
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;

        private const string CartSessionKey = "Cart";

        public CartController(ApplicationDbContext context)
        {
            _context = context;
        }

        private CartModel GetCart()
        {
            var json = HttpContext.Session.GetString(CartSessionKey);

            if (string.IsNullOrEmpty(json))
                return new CartModel();

            return JsonSerializer.Deserialize<CartModel>(json)
                   ?? new CartModel();
        }

        private void SaveCart(CartModel cart)
        {
            var json = JsonSerializer.Serialize(cart);

            HttpContext.Session.SetString(CartSessionKey, json);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToCart(int variantId)
        {
            var variant = await _context.ProductVariants
                .Include(v => v.Product)
                .FirstOrDefaultAsync(v =>
                    v.Id == variantId &&
                    v.Status == "available" &&
                    v.Product != null &&
                    v.Product.Status == "active");

            if (variant == null)
            {
                TempData["CartError"] = "Phiên bản này hiện không còn hàng.";
                return RedirectToAction("Index", "Home");
            }

            var cart = GetCart();

            var existed = cart.Items.Any(x =>
                x.ProductVariantId == variant.Id);

            if (existed)
            {
                TempData["CartError"] = "Thiết bị này đã có trong giỏ hàng.";
            }
            else
            {
                cart.Items.Add(new CartItemModel
                {
                    ProductVariantId = variant.Id,
                    ProductId = variant.ProductId,
                    ProductName = variant.Product!.Name,
                    Thumbnail = variant.Product.Thumbnail,
                    Variant = variant.Variant ?? "Phiên bản tiêu chuẩn",
                    Price = variant.SalePrice,
                    Quantity = 1
                });

                SaveCart(cart);

                TempData["CartSuccess"] = "Đã thêm sản phẩm vào giỏ hàng.";
            }

            return RedirectToAction(
                "Details",
                "Product",
                new { id = variant.ProductId });
        }

        [HttpGet]
        public IActionResult Index()
        {
            var cart = GetCart();

            return View(cart);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Remove(int variantId)
        {
            var cart = GetCart();

            cart.Items.RemoveAll(x =>
                x.ProductVariantId == variantId);

            SaveCart(cart);

            TempData["CartSuccess"] = "Đã xóa sản phẩm khỏi giỏ hàng.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Clear()
        {
            SaveCart(new CartModel());

            return RedirectToAction(nameof(Index));
        }
    }
}