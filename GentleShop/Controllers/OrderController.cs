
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
        private readonly VNPayService _vnpayService;

        private readonly IConfiguration _configuration;

        private const string PendingPaymentSessionKey = "PendingPaymentCheckout";

        public OrderController(
    ApplicationDbContext context,
    MomoService momoService,
    VNPayService vnpayService,
    ILogger<OrderController> logger,
    IConfiguration configuration)
        {
            _context = context;
            _momoService = momoService;
            _vnpayService = vnpayService;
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
                TempData["CartError"] = "Giỏ hàng của bạn đang trống!";
                return RedirectToAction("Index", "Cart");
            }

            var customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null)
            {
                return RedirectToAction("Login", "Auth");
            }

            var now = DateTime.Now;

            var vouchers = await _context.Vouchers
                .Where(v =>
                    v.Status == "active" &&
                    v.Quantity > 0 &&
                    v.StartDate <= now &&
                    v.EndDate >= now &&
                    v.MinAmount <= cart.TotalAmount)
                .OrderBy(v => v.MinAmount)
                .ToListAsync();

            var model = new CheckoutViewModel
            {
                Cart = cart,

                Order = new Order
                {
                    PaymentMethod = "cod"
                },

                AvailableVouchers = vouchers,
                DiscountAmount = 0,
                FinalAmount = cart.TotalAmount
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {
            try
            {
                var cart = GetCart();

                if (!cart.Items.Any())
                {
                    TempData["CheckoutError"] = "Giỏ hàng đang trống.";
                    return RedirectToAction("Index", "Cart");
                }

                var customerId = HttpContext.Session.GetInt32("UserId");

                if (customerId == null)
                {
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

                    TempData["CheckoutError"] = string.Join(" | ", errors);

                    await PrepareCheckoutViewModel(model, cart);
                    return View(model);
                }

                if (cart.Items.Any(x => x.Quantity <= 0))
                {
                    TempData["CheckoutError"] =
                        "Số lượng sản phẩm không hợp lệ.";

                    await PrepareCheckoutViewModel(model, cart);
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
                        "Một hoặc nhiều sản phẩm không còn!";

                    await PrepareCheckoutViewModel(model, cart);
                    return View(model);
                }

                // Tính tổng tiền sản phẩm từ database.
                decimal subtotal = 0;

                foreach (var item in cart.Items)
                {
                    var variant = variants.First(
                        v => v.Id == item.ProductVariantId);

                    subtotal += variant.SalePrice * item.Quantity;
                }

                var voucherId = model.Order.VoucherId;

                // ================= ONLINE PAYMENT =================

                if (model.Order.PaymentMethod == "momo" ||
                    model.Order.PaymentMethod == "vnpay")
                {
                    // Kiểm tra voucher trước khi tạo giao dịch.
                    decimal discountAmount = 0;

                    if (voucherId.HasValue)
                    {
                        var voucher = await _context.Vouchers
                            .FirstOrDefaultAsync(v =>
                                v.Id == voucherId.Value &&
                                v.Status == "active" &&
                                v.Quantity > 0 &&
                                v.StartDate <= DateTime.Now &&
                                v.EndDate >= DateTime.Now &&
                                v.MinAmount <= subtotal);

                        if (voucher == null)
                        {
                            TempData["CheckoutError"] =
                                "Voucher không hợp lệ hoặc đã hết lượt sử dụng.";

                            await PrepareCheckoutViewModel(model, cart);
                            return View(model);
                        }

                        discountAmount = CalculateVoucherDiscount(
                            voucher,
                            subtotal);
                    }

                    decimal finalAmount = subtotal - discountAmount;

                    var pendingItems = new List<PendingPaymentItem>();

                    foreach (var item in cart.Items)
                    {
                        var variant = variants.First(
                            v => v.Id == item.ProductVariantId);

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

                        TotalPrice = finalAmount,
                        PaymentMethod = model.Order.PaymentMethod,

                        VoucherId = voucherId,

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
                            var paymentUrl = _vnpayService.GenerateVNPayUrl(
                                pending.OrderCode,
                                pending.TotalPrice);

                            return Redirect(paymentUrl);
                        }
                    }
                    catch
                    {
                        HttpContext.Session.Remove(PendingPaymentSessionKey);

                        TempData["CheckoutError"] =
                            "Không thể khởi tạo thanh toán. Vui lòng thử lại.";

                        await PrepareCheckoutViewModel(model, cart);
                        return View(model);
                    }
                }

                // ================= COD PAYMENT =================

                if (model.Order.PaymentMethod == "cod")
                {
                    await using var transaction =
                        await _context.Database.BeginTransactionAsync();

                    try
                    {
                        // Trừ voucher trong transaction.
                        var discountAmount = await UseVoucherAsync(
                            voucherId,
                            subtotal);

                        var finalAmount = subtotal - discountAmount;

                        var order = new Order
                        {
                            Code = "GS" + DateTime.Now.ToString(
                                "yyyyMMddHHmmssfff")
                                + Guid.NewGuid().ToString("N")[..6],

                            CustomerId = customerId.Value,

                            VoucherId = voucherId,

                            FullName = model.Order.FullName.Trim(),
                            Phone = model.Order.Phone.Trim(),
                            Address = model.Order.Address?.Trim(),
                            Note = model.Order.Note?.Trim(),

                            TotalPrice = finalAmount,

                            PaymentMethod = "cod",
                            PaymentStatus = "pending",
                            Status = "pending",

                            CreatedAt = DateTime.Now,
                            UpdatedAt = DateTime.Now,

                            OrderDetails = new List<OrderDetail>()
                        };

                        foreach (var item in cart.Items)
                        {
                            var variant = variants.First(
                                v => v.Id == item.ProductVariantId);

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

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();

                        SaveCart(new CartModel());

                        TempData["OrderSuccess"] =
                            "Đặt hàng thành công! Bạn sẽ thanh toán khi nhận hàng.";

                        return RedirectToAction(
                            nameof(Invoice),
                            new { id = order.Id });
                    }
                    catch
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                }

                TempData["CheckoutError"] =
                    "Phương thức thanh toán không hợp lệ.";

                await PrepareCheckoutViewModel(model, cart);
                return View(model);
            }
            catch (Exception)
            {
                TempData["CheckoutError"] =
                    "Đã xảy ra lỗi hệ thống khi đặt hàng.";

                return RedirectToAction(nameof(Checkout));
            }
        }
        private async Task PrepareCheckoutViewModel(
    CheckoutViewModel model,
    CartModel cart)
        {
            model.Cart = cart;

            var now = DateTime.Now;

            model.AvailableVouchers = await _context.Vouchers
                .Where(v =>
                    v.Status == "active" &&
                    v.Quantity > 0 &&
                    v.StartDate <= now &&
                    v.EndDate >= now &&
                    v.MinAmount <= cart.TotalAmount)
                .OrderBy(v => v.MinAmount)
                .ToListAsync();
        }

        [HttpGet]
        public async Task<IActionResult> Invoice(int id)
        {
            var customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null)
                return RedirectToAction("Login", "Auth");

            var order = await _context.Orders
                .Include(o => o.Voucher)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.ProductVariant)
                        .ThenInclude(v => v.Product)
                .FirstOrDefaultAsync(o =>
                    o.Id == id && o.CustomerId == customerId.Value);

            if (order == null)
                return NotFound();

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
                    nameof(Invoice),
                    new { id = order.Id });
            }
            catch (Exception ex)
            {
                return RedirectToAction("Index", "Home");
            }
        }

        [HttpGet]
        public async Task<IActionResult> History(string? status)
        {
            var customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null)
            {
                TempData["OrderError"] =
                    "Vui lòng đăng nhập để xem lịch sử đơn hàng.";

                return RedirectToAction("Login", "Auth");
            }

            var query = _context.Orders
                .AsNoTracking()
                .Where(o => o.CustomerId == customerId.Value);

            if (!string.IsNullOrWhiteSpace(status))
            {
                status = status.Trim().ToLower();

                var validStatuses = new[]
                {
                "pending",
                "confirmed",
                "shipping",
                "completed",
                "cancelled"
            };

                if (validStatuses.Contains(status))
                {
                    if (status == "completed")
                    {
                        query = query.Where(o =>
                            o.Status == "completed" ||
                            o.Status == "delivered");
                    }
                    else
                    {
                        query = query.Where(o =>
                            o.Status.ToLower() == status);
                    }
                }
                else
                {
                    query = query.Where(o => false);
                }
            }

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            return View("History", orders);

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
                    nameof(Invoice),
                    new { id = order.Id });
            }
            catch (Exception ex)
            {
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

            var existingOrder = await _context.Orders
                .FirstOrDefaultAsync(o => o.Code == pending.OrderCode);

            if (existingOrder != null)
            {
                await transaction.RollbackAsync();
                return existingOrder;
            }

            var variants = await _context.ProductVariants
                .Include(v => v.Product)
                .Where(v => variantIds.Contains(v.Id))
                .ToListAsync();

            if (variants.Count != variantIds.Count)
            {
                throw new InvalidOperationException(
                    "Một số sản phẩm không còn tồn tại.");
            }

            if (variants.Any(v =>
                v.Status != "available" ||
                v.Product == null ||
                v.Product.Status != "active"))
            {
                throw new InvalidOperationException(
                    "Một số sản phẩm đã được đặt bởi khách hàng khác.");
            }

            if (pending.Items.Any(x => x.Quantity <= 0))
            {
                throw new InvalidOperationException(
                    "Số lượng sản phẩm không hợp lệ.");
            }

            foreach (var item in pending.Items)
            {
                var variant = variants.First(
                    v => v.Id == item.ProductVariantId);

                if (variant.SalePrice != item.UnitPrice)
                {
                    throw new InvalidOperationException(
                        "Giá sản phẩm đã thay đổi. Không thể tạo đơn hàng.");
                }
            }

            decimal subtotal = 0;

            foreach (var item in pending.Items)
            {
                var variant = variants.First(
                    v => v.Id == item.ProductVariantId);

                subtotal += variant.SalePrice * item.Quantity;
            }

            var discountAmount = await UseVoucherAsync(
                pending.VoucherId,
                subtotal);

            var finalAmount = subtotal - discountAmount;

            if (finalAmount != pending.TotalPrice)
            {
                throw new InvalidOperationException(
                    "Giá trị đơn hàng không khớp với giao dịch thanh toán.");
            }

            var order = new Order
            {
                Code = pending.OrderCode,
                CustomerId = pending.CustomerId,

                VoucherId = pending.VoucherId,

                FullName = pending.FullName,
                Phone = pending.Phone,
                Address = pending.Address,
                Note = pending.Note,

                TotalPrice = finalAmount,

                PaymentMethod = pending.PaymentMethod,
                PaymentStatus = "paid",
                Status = "pending",

                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,

                OrderDetails = new List<OrderDetail>()
            };

            foreach (var item in pending.Items)
            {
                var variant = variants.First(
                    v => v.Id == item.ProductVariantId);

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

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return order;
        }
        private decimal CalculateVoucherDiscount(
    Voucher voucher,
    decimal subtotal)
        {
            if (voucher.Type == "percent")
            {
                return Math.Min(
                    subtotal,
                    subtotal * voucher.DiscountValue / 100);
            }

            if (voucher.Type == "fixed")
            {
                return Math.Min(subtotal, voucher.DiscountValue);
            }

            throw new InvalidOperationException(
                "Loại voucher không hợp lệ.");
        }

        private async Task<decimal> UseVoucherAsync(
            int? voucherId,
            decimal subtotal)
        {
            if (!voucherId.HasValue)
                return 0;

            var now = DateTime.Now;

            var voucher = await _context.Vouchers
                .FirstOrDefaultAsync(v =>
                    v.Id == voucherId.Value &&
                    v.Status == "active" &&
                    v.Quantity > 0 &&
                    v.StartDate <= now &&
                    v.EndDate >= now &&
                    v.MinAmount <= subtotal);

            if (voucher == null)
            {
                throw new InvalidOperationException(
                    "Voucher không hợp lệ, đã hết lượt hoặc không còn hiệu lực.");
            }

            var discount = CalculateVoucherDiscount(voucher, subtotal);

            var affectedRows = await _context.Vouchers
                .Where(v =>
                    v.Id == voucher.Id &&
                    v.Status == "active" &&
                    v.Quantity > 0 &&
                    v.StartDate <= now &&
                    v.EndDate >= now &&
                    v.MinAmount <= subtotal)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(v => v.Quantity, v => v.Quantity - 1)
                    .SetProperty(v => v.UpdatedAt, now));

            if (affectedRows == 0)
            {
                throw new InvalidOperationException(
                    "Voucher vừa hết lượt sử dụng hoặc không còn hiệu lực.");
            }

            return discount;
        }


    }
}
