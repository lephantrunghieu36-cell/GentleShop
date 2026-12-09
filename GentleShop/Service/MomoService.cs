
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Net.Http.Json;

namespace GentleShop.Service
{
    public class MomoService
    {
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;

        public MomoService(
            IConfiguration configuration,
            HttpClient httpClient)
        {
            _configuration = configuration;
            _httpClient = httpClient;
        }

        public async Task<JsonElement> CreatePayment(
            string orderId,
            long amount)
        {
            var partnerCode = _configuration["Momo:PartnerCode"]!;
            var accessKey = _configuration["Momo:AccessKey"]!;
            var secretKey = _configuration["Momo:SecretKey"]!;

            var requestId = Guid.NewGuid().ToString();
            var orderInfo = "Thanh toán đơn hàng GentleShop";
            var redirectUrl = _configuration["Momo:RedirectUrl"]!;
            var ipnUrl = _configuration["Momo:IpnUrl"]!;
            var requestType = "payWithATM";
            var extraData = "";

            var rawSignature =
                $"accessKey={accessKey}" +
                $"&amount={amount}" +
                $"&extraData={extraData}" +
                $"&ipnUrl={ipnUrl}" +
                $"&orderId={orderId}" +
                $"&orderInfo={orderInfo}" +
                $"&partnerCode={partnerCode}" +
                $"&redirectUrl={redirectUrl}" +
                $"&requestId={requestId}" +
                $"&requestType={requestType}";

            var signature = HmacSHA256(
                rawSignature,
                secretKey);

            var data = new
            {
                partnerCode,
                accessKey,
                requestId,
                amount = amount.ToString(),
                orderId,
                orderInfo,
                redirectUrl,
                ipnUrl,
                requestType,
                extraData,
                signature
            };

            var endpoint =
                _configuration["Momo:Endpoint"]!;

            var response = await _httpClient.PostAsJsonAsync(
                endpoint,
                data);

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<JsonElement>();

            return result;
        }

        private static string HmacSHA256(
            string data,
            string key)
        {
            using var hmac = new HMACSHA256(
                Encoding.UTF8.GetBytes(key));

            var hash = hmac.ComputeHash(
                Encoding.UTF8.GetBytes(data));

            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}
