
using GentleShop.Models;
using GentleShop.Service;
using GentleShop.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;

namespace GentleShop.Controllers
{
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;

        private const string CartSessionKey = "Cart";

        private readonly MomoService _momoService;

        private readonly IConfiguration _configuration;

        private const string PendingPaymentSessionKey = "PendingPaymentCheckout";

        public OrderController(
    ApplicationDbContext context,
    MomoService momoService,
    ILogger<OrderController> logger,
    IConfiguration configuration)
        {
            _context = context;
            _momoService = momoService;
            _logger = logger;
            _configuration = configuration;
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

            var customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            return View(model);
        }
        private readonly ILogger<OrderController> _logger;

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {

            try
            {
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


                    if (model.Order.PaymentMethod == "momo" ||
                        model.Order.PaymentMethod == "vnpay")
                    {
                        totalPrice = 0;
                        var pendingItems = new List<PendingPaymentItem>();

                        foreach (var item in cart.Items)
                        {
                            if (item.Quantity <= 0)
                            {
                                TempData["CheckoutError"] =
                                    "Số lượng sản phẩm không hợp lệ.";

                                model.Cart = cart;
                                return View(model);
                            }

                            var variant = variants.First(v =>
                                v.Id == item.ProductVariantId);

                            totalPrice += variant.SalePrice * item.Quantity;

                            pendingItems.Add(new PendingPaymentItem
                            {
                                ProductVariantId = variant.Id,
                                Quantity = item.Quantity,
                                UnitPrice = variant.SalePrice
                            });
                        }

                        var orderCode =
                            "GS" + DateTime.Now.ToString("yyyyMMddHHmmssfff")
                            + Guid.NewGuid().ToString("N")[..6];

                        var pending = new PendingPaymentCheckout
                        {
                            OrderCode = orderCode,
                            CustomerId = customerId.Value,

                            FullName = model.Order.FullName.Trim(),
                            Phone = model.Order.Phone.Trim(),
                            Address = model.Order.Address?.Trim(),
                            Note = model.Order.Note?.Trim(),

                            TotalPrice = totalPrice,
                            PaymentMethod = model.Order.PaymentMethod,

                            Items = pendingItems
                        };

                        HttpContext.Session.SetString(
                            PendingPaymentSessionKey,
                            JsonSerializer.Serialize(pending));

                        try
                        {
                            if (pending.PaymentMethod == "momo")
                            {
                                var momoResult = await _momoService.CreatePayment(
                                    pending.OrderCode,
                                    (long)pending.TotalPrice);

                                if (momoResult.TryGetProperty(
                                        "resultCode", out var resultCode) &&
                                    resultCode.GetInt32() == 0 &&
                                    momoResult.TryGetProperty(
                                        "payUrl", out var payUrl))
                                {
                                    return Redirect(payUrl.GetString()!);
                                }

                                throw new InvalidOperationException(
                                    "MoMo không thể khởi tạo giao dịch.");
                            }

                            if (pending.PaymentMethod == "vnpay")
                            {
                                var paymentUrl = GenerateVNPayUrl(
                                    pending.OrderCode,
                                    pending.TotalPrice);

                                return Redirect(paymentUrl);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(
                                ex,
                                "Không thể khởi tạo thanh toán {PaymentMethod}",
                                pending.PaymentMethod);

                            HttpContext.Session.Remove(PendingPaymentSessionKey);

                            TempData["CheckoutError"] =
                                "Không thể khởi tạo thanh toán. Vui lòng thử lại.";

                            model.Cart = cart;
                            return View(model);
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
            try
            {
                var orderCode = Request.Query["orderId"].ToString();
                var resultCode = Request.Query["resultCode"].ToString();

                if (resultCode != "0")
                {
                    HttpContext.Session.Remove(PendingPaymentSessionKey);

                    TempData["CheckoutError"] =
                        "Thanh toán MoMo không thành công. Bạn có thể thử lại.";

                    return RedirectToAction(nameof(Checkout));
                }

                var pendingJson = HttpContext.Session.GetString(
                    PendingPaymentSessionKey);

                if (string.IsNullOrEmpty(pendingJson))
                    return BadRequest("Không tìm thấy thông tin thanh toán.");

                var pending =
                    JsonSerializer.Deserialize<PendingPaymentCheckout>(
                        pendingJson);

                if (pending == null ||
                    pending.PaymentMethod != "momo" ||
                    pending.OrderCode != orderCode)
                {
                    return BadRequest("Thông tin đơn hàng không hợp lệ.");
                }

                if (!long.TryParse(
                    Request.Query["amount"],
                    out var receivedAmount) ||
                    receivedAmount != decimal.ToInt64(
                        Math.Round(pending.TotalPrice, 0)))
                {
                    return BadRequest("Số tiền thanh toán không khớp.");
                }

                var order = await CreateOrderFromPendingPayment(pending);

                SaveCart(new CartModel());
                HttpContext.Session.Remove(PendingPaymentSessionKey);

                TempData["OrderSuccess"] =
                    "Thanh toán MoMo thành công! Đơn hàng đã được tạo.";

                return RedirectToAction(
                    nameof(CheckoutSuccess),
                    new { id = order.Id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "MoMo return processing failed.");
                return RedirectToAction("Index", "Home");
            }
        }

        private string GenerateVNPayUrl(
            string orderCode,
            decimal totalPrice)
        {
            var tmnCode = _configuration["VnPay:TmnCode"];
            var secretKey = _configuration["VnPay:HashSecret"];
            var paymentUrl = _configuration["VnPay:PaymentUrl"];

            if (string.IsNullOrWhiteSpace(tmnCode) ||
                string.IsNullOrWhiteSpace(secretKey) ||
                string.IsNullOrWhiteSpace(paymentUrl))
            {
                throw new InvalidOperationException(
                    "VNPay configuration is missing.");
            }

            var amount = decimal.ToInt64(
                Math.Round(totalPrice * 100m, 0));

            var now = DateTime.UtcNow.AddHours(7);

            var parameters = new SortedDictionary<string, string>(
                StringComparer.Ordinal)
            {
                ["vnp_Version"] = "2.1.0",
                ["vnp_Command"] = "pay",
                ["vnp_TmnCode"] = tmnCode,
                ["vnp_Amount"] = amount.ToString(),
                ["vnp_CurrCode"] = "VND",
                ["vnp_BankCode"] = "NCB",
                ["vnp_TxnRef"] = orderCode,
                ["vnp_OrderInfo"] = "Thanh toan don hang: " + orderCode,
                ["vnp_OrderType"] = "other",
                ["vnp_Locale"] = "vn",
                ["vnp_ReturnUrl"] = Url.Action(
                    nameof(VnPayReturn),
                    "Order",
                    null,
                    Request.Scheme)!,
                ["vnp_IpAddr"] = GetClientIpAddress(),
                ["vnp_CreateDate"] = now.ToString("yyyyMMddHHmmss"),
                ["vnp_ExpireDate"] = now.AddMinutes(15)
                    .ToString("yyyyMMddHHmmss")
            };

            var hashData = BuildVNPayQuery(parameters);
            var secureHash = HmacSHA512(secretKey, hashData);
            var queryString = BuildVNPayQuery(parameters);

            return paymentUrl + "?" + queryString
                + "&vnp_SecureHash=" + secureHash;
        }



        [HttpGet]
        public async Task<IActionResult> VnPayReturn()
        {
            try
            {
                var orderCode = Request.Query["vnp_TxnRef"].ToString();
                var responseCode = Request.Query["vnp_ResponseCode"].ToString();
                var transactionStatus =
                    Request.Query["vnp_TransactionStatus"].ToString();

                if (responseCode != "00" || transactionStatus != "00")
                {
                    HttpContext.Session.Remove(PendingPaymentSessionKey);

                    TempData["CheckoutError"] =
                        "Thanh toán VNPay không thành công. Bạn có thể thử lại.";

                    return RedirectToAction(nameof(Checkout));
                }

                var pendingJson = HttpContext.Session.GetString(
                    PendingPaymentSessionKey);

                if (string.IsNullOrEmpty(pendingJson))
                    return BadRequest("Không tìm thấy thông tin thanh toán.");

                var pending =
                    JsonSerializer.Deserialize<PendingPaymentCheckout>(
                        pendingJson);

                if (pending == null ||
                    pending.PaymentMethod != "vnpay" ||
                    pending.OrderCode != orderCode)
                {
                    return BadRequest("Thông tin đơn hàng không hợp lệ.");
                }

                if (!long.TryParse(
                    Request.Query["vnp_Amount"],
                    out var receivedAmount))
                {
                    return BadRequest("Số tiền thanh toán không hợp lệ.");
                }

                var expectedAmount = decimal.ToInt64(
                    Math.Round(pending.TotalPrice * 100m, 0));

                if (receivedAmount != expectedAmount)
                    return BadRequest("Số tiền thanh toán không khớp.");

                var order = await CreateOrderFromPendingPayment(pending);

                SaveCart(new CartModel());
                HttpContext.Session.Remove(PendingPaymentSessionKey);

                TempData["OrderSuccess"] =
                    "Thanh toán VNPay thành công! Đơn hàng đã được tạo.";

                return RedirectToAction(
                    nameof(CheckoutSuccess),
                    new { id = order.Id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "VNPay return processing failed.");

                TempData["CheckoutError"] =
                    "Không thể xác nhận thanh toán hoặc tạo đơn hàng. Vui lòng liên hệ hỗ trợ.";

                return RedirectToAction(nameof(Checkout));
            }
        }


        private async Task<Order> CreateOrderFromPendingPayment(
            PendingPaymentCheckout pending)
        {
            var variantIds = pending.Items
                .Select(x => x.ProductVariantId)
                .Distinct()
                .ToList();

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            var variants = await _context.ProductVariants
                .Include(v => v.Product)
                .Where(v => variantIds.Contains(v.Id))
                .ToListAsync();

            if (variants.Count != variantIds.Count)
                throw new InvalidOperationException(
                    "Một số sản phẩm không còn tồn tại.");

            if (variants.Any(v =>
                v.Status != "available" ||
                v.Product == null ||
                v.Product.Status != "active"))
            {
                throw new InvalidOperationException(
                    "Một số sản phẩm đã được đặt bởi khách hàng khác.");
            }

            if (pending.Items.Any(x => x.Quantity <= 0))
                throw new InvalidOperationException("Số lượng sản phẩm không hợp lệ.");

            var currentTotal = pending.Items.Sum(item =>
            {
                var variant = variants.First(v =>
                    v.Id == item.ProductVariantId);

                return variant.SalePrice * item.Quantity;
            });

            if (currentTotal != pending.TotalPrice)
                throw new InvalidOperationException(
                    "Giá trị đơn hàng đã thay đổi.");

            var existingOrder = await _context.Orders
                .FirstOrDefaultAsync(o => o.Code == pending.OrderCode);

            if (existingOrder != null)
            {
                await transaction.RollbackAsync();
                return existingOrder;
            }

            var order = new Order
            {
                Code = pending.OrderCode,
                CustomerId = pending.CustomerId,

                FullName = pending.FullName,
                Phone = pending.Phone,
                Address = pending.Address,
                Note = pending.Note,

                TotalPrice = pending.TotalPrice,
                PaymentMethod = pending.PaymentMethod,
                PaymentStatus = "paid",
                Status = "pending",

                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,

                OrderDetails = new List<OrderDetail>()
            };

            foreach (var item in pending.Items)
            {
                var variant = variants.First(v =>
                    v.Id == item.ProductVariantId);

                order.OrderDetails.Add(new OrderDetail
                {
                    ProductVariantId = variant.Id,
                    Imei = variant.Imei,
                    Subtotal = item.UnitPrice * item.Quantity,
                    WarrantyStart = variant.WarrantyStart,
                    WarrantyEnd = variant.WarrantyEnd,
                    Status = "normal"
                });

                variant.Status = "reserved";
            }

            _context.Orders.Add(order);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return order;
        }

        private string BuildVNPayQuery(
            SortedDictionary<string, string> parameters)
        {
            return string.Join("&",
                parameters
                    .Where(x => !string.IsNullOrEmpty(x.Value))
                    .Select(x =>
                        HttpUtility.UrlEncode(x.Key, Encoding.UTF8)
                        + "="
                        + HttpUtility.UrlEncode(x.Value, Encoding.UTF8)));
        }

        private string HmacSHA512(string key, string data)
        {
            var keyBytes = Encoding.UTF8.GetBytes(key);
            var dataBytes = Encoding.UTF8.GetBytes(data);

            using var hmac = new HMACSHA512(keyBytes);

            var hash = hmac.ComputeHash(dataBytes);

            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private string GetClientIpAddress()
        {
            return HttpContext.Connection.RemoteIpAddress?.ToString()
                   ?? "127.0.0.1";
        }

    }
}
