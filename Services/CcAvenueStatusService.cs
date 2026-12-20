using CcAvenueSample.Api;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Web;
using static SWWebAPI.Controllers.PaymentController;

namespace SWWebAPI.Services
{
    public class CcAvenueStatusService
    {
        private readonly HttpClient _http;
        private readonly CcAvenueOptions _o;

        public CcAvenueStatusService(HttpClient http, IOptions<CcAvenueOptions> o)
        {
            _http = http;
            _o = o.Value;
        }

        public async Task<Dictionary<string, JsonElement>> GetOrderStatusAsync(string orderNo, string referenceNo)
        {
            var json = JsonSerializer.Serialize(new { order_no = orderNo, reference_no = referenceNo });

            var body = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["enc_request"] = CcAvenueCrypto.Encrypt(json, _o.WorkingKey),
                ["access_code"] = _o.AccessCode,
                ["command"] = "orderStatusTracker",
                ["request_type"] = "JSON",
                ["response_type"] = "JSON",
                ["version"] = "1.1"
            });

            var res = await _http.PostAsync(_o.StatusApiUrl, body);
            var text = (await res.Content.ReadAsStringAsync()).Trim();

            var parsed = HttpUtility.ParseQueryString(text);
            if (parsed["status"] != "0")
                throw new InvalidOperationException(
                    $"CCAvenue status API error: {parsed["enc_response"]} ({parsed["enc_error_code"]})");

            var plain = CcAvenueCrypto.Decrypt(parsed["enc_response"]!.Trim(), _o.WorkingKey);
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(plain)!;
        }
    }
}
