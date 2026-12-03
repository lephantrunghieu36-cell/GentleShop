
using GentleShop.Models;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GentleShop.Controllers
{
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;

        private const string CartSessionKey = "Cart";

        public OrderController(ApplicationDbContext context)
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
            HttpContext.Session.SetString(
                CartSessionKey,
                JsonSerializer.Serialize(cart));
        }

        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            var cart = GetCart();

            if (!cart.Items.Any())
            {
                TempData["CartError"] = "Giỏ hàng của bạn đang trống.";
                return RedirectToAction("Index", "Cart");
            }

            var model = new CheckoutViewModel
            {
                Cart = cart,
                Order = new Order
                {
                    PaymentMethod = "cod"
                }
            };

            var userId = HttpContext.Session.GetString("UserId");

            if (int.TryParse(userId, out int customerId))
            {
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {
            var cart = GetCart();

            if (!cart.Items.Any())
            {
                TempData["CheckoutError"] = "Giỏ hàng đang trống.";
                return RedirectToAction("Index", "Cart");
            }

            var userId = HttpContext.Session.GetString("UserId");

            if (!int.TryParse(userId, out int customerId))
            {
                TempData["CheckoutError"] =
                    "Vui lòng đăng nhập trước khi đặt hàng.";

                return RedirectToAction("Login", "Auth");
            }

            if (model.Order.PaymentMethod != "cod")
            {
                TempData["CheckoutError"] =
                    "Phương thức thanh toán này chưa được hỗ trợ.";

                model.Cart = cart;
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                model.Cart = cart;
                return View(model);
            }

            var variantIds = cart.Items
                .Select(x => x.ProductVariantId)
                .Distinct()
                .ToList();

            var variants = await _context.ProductVariants
                .Include(v => v.Product)
                .Where(v => variantIds.Contains(v.Id))
                .ToListAsync();

            if (variants.Count != variantIds.Count ||
                variants.Any(v =>
                    v.Status != "available" ||
                    v.Product == null ||
                    v.Product.Status != "active"))
            {
                TempData["CheckoutError"] =
                    "Một hoặc nhiều sản phẩm trong giỏ hàng không còn khả dụng.";

                model.Cart = cart;
                return View(model);
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                decimal totalPrice = 0;

                foreach (var item in cart.Items)
                {
                    var variant = variants.First(v =>
                        v.Id == item.ProductVariantId);

                    totalPrice += variant.SalePrice * item.Quantity;
                }

                var order = new Order
                {
                    Code = "GS" + DateTime.Now.ToString(
                        "yyyyMMddHHmmssfff"),

                    CustomerId = customerId,

                    FullName = model.Order.FullName.Trim(),
                    Phone = model.Order.Phone.Trim(),
                    Address = model.Order.Address?.Trim(),
                    Note = model.Order.Note?.Trim(),

                    TotalPrice = totalPrice,

                    PaymentMethod = "cod",
                    PaymentStatus = "pending",
                    Status = "pending",

                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now,

                    OrderDetails = new List<OrderDetail>()
                };

                foreach (var item in cart.Items)
                {
                    var variant = variants.First(v =>
                        v.Id == item.ProductVariantId);

                    var detail = new OrderDetail
                    {
                        ProductVariantId = variant.Id,
                        Imei = variant.Imei,
                        Subtotal = variant.SalePrice * item.Quantity,
                        WarrantyStart = variant.WarrantyStart,
                        WarrantyEnd = variant.WarrantyEnd,
                        Status = "normal"
                    };

                    order.OrderDetails.Add(detail);

                    variant.Status = "reserved";
                }

                _context.Orders.Add(order);

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                SaveCart(new CartModel());

                TempData["OrderSuccess"] =
                    "Đặt hàng thành công! Bạn sẽ thanh toán khi nhận hàng.";

                return RedirectToAction(
                    nameof(CheckoutSuccess),
                    new { id = order.Id });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();

                TempData["CheckoutError"] =
                    "Đã xảy ra lỗi khi tạo đơn hàng. Vui lòng thử lại.";

                model.Cart = cart;

                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> CheckoutSuccess(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(d => d.ProductVariant)
                        .ThenInclude(v => v!.Product)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound();

            var userId = HttpContext.Session.GetString("UserId");

            if (!int.TryParse(userId, out int customerId) ||
                order.CustomerId != customerId)
            {
                return Forbid();
            }

            return View(order);
        }
    }
}
