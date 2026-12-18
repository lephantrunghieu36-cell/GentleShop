using GentleShop.Utils;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace GentleShop.Service
{
    public class VNPayService
    {

        private readonly IConfiguration _configuration;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public VNPayService(

    IConfiguration configuration, IHttpContextAccessor httpContextAccessor
    )
        {
            _configuration = configuration;
            _httpContextAccessor = httpContextAccessor;
        }

        public string GenerateVNPayUrl(string orderCode, decimal totalPrice)
        {
            var returnUrl = _configuration["VnPay:ReturnUrl"];
            var paymentUrl = _configuration["VnPay:Url"];
            var tmnCode = _configuration["VnPay:TmnCode"];
            var hashSecret = _configuration["VnPay:HashSecret"];

            if (string.IsNullOrWhiteSpace(returnUrl) ||
                string.IsNullOrWhiteSpace(paymentUrl) ||
                string.IsNullOrWhiteSpace(tmnCode) ||
                string.IsNullOrWhiteSpace(hashSecret))
            {
                throw new InvalidOperationException(
                    "Thông tin cấu hình VNPay chưa đầy đủ.");
            }

            if (string.IsNullOrWhiteSpace(orderCode))
            {
                throw new ArgumentException("Mã đơn hàng không hợp lệ.");
            }

            if (totalPrice <= 0)
            {
                throw new ArgumentException("Số tiền thanh toán phải lớn hơn 0.");
            }

            var amount = decimal.ToInt64(
                Math.Round(totalPrice * 100m, 0));

            var vnpay = new VnPayLibrary();

            vnpay.AddRequestData("vnp_Version", VnPayLibrary.VERSION);
            vnpay.AddRequestData("vnp_Command", "pay");
            vnpay.AddRequestData("vnp_TmnCode", tmnCode);

            vnpay.AddRequestData(
                "vnp_Amount",
                amount.ToString(CultureInfo.InvariantCulture));

            vnpay.AddRequestData(
                "vnp_CreateDate",
                DateTime.Now.ToString("yyyyMMddHHmmss"));

            vnpay.AddRequestData("vnp_CurrCode", "VND");
            vnpay.AddRequestData("vnp_IpAddr", GetClientIpAddress());
            vnpay.AddRequestData("vnp_Locale", "vn");

            vnpay.AddRequestData(
                "vnp_OrderInfo",
                "Thanh toan don hang " + orderCode);

            vnpay.AddRequestData("vnp_OrderType", "other");
            vnpay.AddRequestData("vnp_ReturnUrl", returnUrl);
            vnpay.AddRequestData("vnp_TxnRef", orderCode);

            return vnpay.CreateRequestUrl(paymentUrl, hashSecret);
        }


        public string BuildVNPayQuery(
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

        public string HmacSHA512(string key, string data)
        {
            var keyBytes = Encoding.UTF8.GetBytes(key);
            var dataBytes = Encoding.UTF8.GetBytes(data);

            using var hmac = new HMACSHA512(keyBytes);

            var hash = hmac.ComputeHash(dataBytes);

            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public string GetClientIpAddress()
        {
            return _httpContextAccessor.HttpContext?
                       .Connection.RemoteIpAddress?.ToString()
                   ?? "127.0.0.1";
        }
    }
}
