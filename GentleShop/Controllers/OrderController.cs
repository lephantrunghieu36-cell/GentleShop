
using GentleShop.Models;
using GentleShop.Service;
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

        private readonly MomoService _momoService;

        public OrderController(
    ApplicationDbContext context,
    MomoService momoService,
    ILogger<OrderController> logger)
        {
            _context = context;
            _momoService = momoService;
            _logger = logger;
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
        private readonly ILogger<OrderController> _logger;

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {
            _logger.LogInformation("========== CHECKOUT START ==========");

            try
            {
                // 1. Kiểm tra giỏ hàng
                var cart = GetCart();

                _logger.LogInformation(
                    "Cart loaded. Item count: {Count}",
                    cart.Items.Count);

                if (!cart.Items.Any())
                {
                    _logger.LogWarning("Checkout failed: Cart is empty.");

                    TempData["CheckoutError"] = "Giỏ hàng đang trống.";
                    return RedirectToAction("Index", "Cart");
                }

                // 2. Kiểm tra Session
                var customerId = HttpContext.Session.GetInt32("UserId");

                _logger.LogInformation(
                    "Session UserId: {UserId}",
                    customerId);

                if (customerId == null)
                {
                    _logger.LogWarning("Checkout failed: User is not logged in.");

                    TempData["CheckoutError"] =
                        "Vui lòng đăng nhập trước khi đặt hàng.";

                    return RedirectToAction("Login", "Auth");
                }

                // 3. Kiểm tra ModelState
                if (!ModelState.IsValid)
                {
                    var errors = ModelState
                        .Where(x => x.Value != null && x.Value.Errors.Count > 0)
                        .SelectMany(x => x.Value!.Errors.Select(e =>
                            $"{x.Key}: {e.ErrorMessage}"))
                        .ToList();

                    _logger.LogWarning(
                        "Checkout ModelState invalid: {Errors}",
                        string.Join(" | ", errors));

                    TempData["CheckoutError"] =
                        string.Join(" | ", errors);

                    model.Cart = cart;
                    return View(model);
                }

                _logger.LogInformation(
                    "Payment method: {PaymentMethod}",
                    model.Order.PaymentMethod);

                // 4. Kiểm tra sản phẩm
                var variantIds = cart.Items
                    .Select(x => x.ProductVariantId)
                    .Distinct()
                    .ToList();

                _logger.LogInformation(
                    "Variant IDs: {VariantIds}",
                    string.Join(",", variantIds));

                var variants = await _context.ProductVariants
                    .Include(v => v.Product)
                    .Where(v => variantIds.Contains(v.Id))
                    .ToListAsync();

                _logger.LogInformation(
                    "Variants found: {Found}/{Expected}",
                    variants.Count,
                    variantIds.Count);

                if (variants.Count != variantIds.Count ||
                    variants.Any(v =>
                        v.Status != "available" ||
                        v.Product == null ||
                        v.Product.Status != "active"))
                {
                    _logger.LogWarning(
                        "Checkout failed: One or more variants are unavailable.");

                    TempData["CheckoutError"] =
                        "Một hoặc nhiều sản phẩm trong giỏ hàng không còn khả dụng.";

                    model.Cart = cart;
                    return View(model);
                }

                // 5. Tạo transaction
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

                    _logger.LogInformation(
                        "Order total: {TotalPrice}",
                        totalPrice);

                    // 6. Tạo Order
                    var order = new Order
                    {
                        Code = "GS" + DateTime.Now.ToString(
                            "yyyyMMddHHmmssfff"),

                        CustomerId = customerId.Value,

                        FullName = model.Order.FullName.Trim(),
                        Phone = model.Order.Phone.Trim(),
                        Address = model.Order.Address?.Trim(),
                        Note = model.Order.Note?.Trim(),

                        TotalPrice = totalPrice,

                        PaymentMethod = model.Order.PaymentMethod,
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

                        order.OrderDetails.Add(new OrderDetail
                        {
                            ProductVariantId = variant.Id,
                            Imei = variant.Imei,
                            Subtotal = variant.SalePrice * item.Quantity,
                            WarrantyStart = variant.WarrantyStart,
                            WarrantyEnd = variant.WarrantyEnd,
                            Status = "normal"
                        });

                        variant.Status = "reserved";
                    }

                    _context.Orders.Add(order);

                    _logger.LogInformation(
                        "Saving order to database. Code: {OrderCode}",
                        order.Code);

                    await _context.SaveChangesAsync();

                    _logger.LogInformation(
                        "Order saved successfully. ID: {OrderId}",
                        order.Id);

                    await transaction.CommitAsync();

                    _logger.LogInformation(
                        "Database transaction committed.");

                    // 7. MoMo
                    if (order.PaymentMethod == "momo")
                    {
                        _logger.LogInformation(
                            "Starting MoMo payment for order {OrderCode}",
                            order.Code);

                        try
                        {
                            var momoResult = await _momoService.CreatePayment(
                                order.Code,
                                (long)order.TotalPrice);

                            _logger.LogInformation(
                                "MoMo response: {Response}",
                                momoResult.ToString());

                            if (momoResult.TryGetProperty(
                                "resultCode", out var resultCode) &&
                                resultCode.GetInt32() == 0 &&
                                momoResult.TryGetProperty(
                                "payUrl", out var payUrl))
                            {
                                SaveCart(new CartModel());

                                _logger.LogInformation(
                                    "Redirecting to MoMo payment URL.");

                                return Redirect(payUrl.GetString()!);
                            }

                            _logger.LogWarning(
                                "MoMo payment creation failed.");

                            TempData["CheckoutError"] =
                                "Không thể tạo thanh toán MoMo. Vui lòng thử lại.";

                            return RedirectToAction(
                                nameof(CheckoutSuccess),
                                new { id = order.Id });
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(
                                ex,
                                "MoMo payment exception for order {OrderCode}",
                                order.Code);

                            TempData["CheckoutError"] =
                                "Không thể kết nối MoMo. Đơn hàng đã được tạo nhưng chưa thanh toán.";

                            return RedirectToAction(
                                nameof(CheckoutSuccess),
                                new { id = order.Id });
                        }
                    }

                    // 8. COD
                    SaveCart(new CartModel());

                    _logger.LogInformation(
                        "COD order completed. Order ID: {OrderId}",
                        order.Id);

                    TempData["OrderSuccess"] =
                        "Đặt hàng thành công! Bạn sẽ thanh toán khi nhận hàng.";

                    return RedirectToAction(
                        nameof(CheckoutSuccess),
                        new { id = order.Id });
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();

                    _logger.LogError(
                        ex,
                        "Database transaction failed during checkout.");

                    TempData["CheckoutError"] =
                        "Đã xảy ra lỗi khi tạo đơn hàng. Vui lòng thử lại.";

                    model.Cart = cart;
                    return View(model);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected checkout exception.");

                TempData["CheckoutError"] =
                    "Đã xảy ra lỗi hệ thống khi đặt hàng.";

                return RedirectToAction(nameof(Checkout));
            }
            finally
            {
                _logger.LogInformation("========== CHECKOUT END ==========");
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

            if (HttpContext.Session.GetInt32("UserId") == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            return View(order);
        }

        [HttpGet]
        public async Task<IActionResult> MomoReturn()
        {
            var resultCode = Request.Query["resultCode"].ToString();
            var orderCode = Request.Query["orderId"].ToString();

            var order = await _context.Orders
                .FirstOrDefaultAsync(o => o.Code == orderCode);

            if (order == null)
                return NotFound();

            if (resultCode == "0")
            {
                TempData["OrderSuccess"] =
                    "MoMo đã xử lý yêu cầu thanh toán. Đang xác nhận giao dịch.";
            }
            else
            {
                TempData["CheckoutError"] =
                    "Thanh toán MoMo chưa thành công. Vui lòng thử lại!";
            }

            return RedirectToAction(
                nameof(CheckoutSuccess),
                new { id = order.Id });
        }
    }
}
