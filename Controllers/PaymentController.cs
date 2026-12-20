using CcAvenueSample.Api;
using MailKit.Search;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Org.BouncyCastle.Ocsp;
using SWWebAPI.Data;
using SWWebAPI.Handler;
using SWWebAPI.Models;
using SWWebAPI.Models.Entities;
using SWWebAPI.Services;
using System.Data;
using System.Globalization;
using System.Net.Http.Headers;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using static SWWebAPI.Controllers.PaymentController;

namespace SWWebAPI.Controllers
{
    [Route("api/payment")]
    [ApiController]
    public class PaymentController : ControllerBase
    {
        private readonly RazorpayClient _razorpay;
        private readonly RazorpayOptions _options;
        private readonly HttpClient _httpClient;
        private readonly ApplicationDbContext _dbContext;
        private readonly IEmailService _emailService;
        private readonly IOptions<CcAvenueOptions> _ccAvenueOptions;
        private readonly SmsService _smsService;
        private readonly ISubscriberService _subscriberService;
        private readonly CcAvenueStatusService _statusService;   // new
        public PaymentController(
            RazorpayClient razorpay,
            IOptions<RazorpayOptions> options, HttpClient httpClient, ApplicationDbContext dbContext, IEmailService emailService, IOptions<CcAvenueOptions> ccAvenueOptions, SmsService smsService, ISubscriberService subscriberService, CcAvenueStatusService statusService)
        {
            _razorpay = razorpay;
            _options = options.Value;
            _httpClient = httpClient;
            _dbContext = dbContext;
            _emailService = emailService;
            _ccAvenueOptions = ccAvenueOptions;
            _smsService = smsService;
            _subscriberService = subscriberService;
            _statusService = statusService;
        }
        // GET: /api/payment/config
        [HttpGet("config")]
        public IActionResult GetConfig()
        {
            var keyId = _options.KeyId;

            if (string.IsNullOrWhiteSpace(keyId) ||
                keyId.StartsWith("YOUR_", StringComparison.Ordinal))
            {
                return Problem(
                    detail: "Configure Razorpay:KeyId in appsettings.Development.json.");
            }

            return Ok(new { keyId });
        }




        private async Task<CreateMagazineSubscriptionResult> CreateMagazineSubscriptionAsync(
       CreateOrderRequest request,
       decimal amount,
       int countryId)
        {
            var result = new CreateMagazineSubscriptionResult();

            var connection = _dbContext.Database.GetDbConnection();

            await using var command = connection.CreateCommand();

            command.CommandText = "dbo.CreateMagazineSubscription";
            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.Add(new SqlParameter("@FullName", request.ShippingAddress!.FullName));

            command.Parameters.Add(new SqlParameter("@Password", request.Password));
            command.Parameters.Add(new SqlParameter("@Email",
                (object?)request.ShippingAddress.Email ?? DBNull.Value));
            command.Parameters.Add(new SqlParameter("@Mobile", request.ShippingAddress.Phone));

            command.Parameters.Add(new SqlParameter("@Address", request.ShippingAddress.Address));
            command.Parameters.Add(new SqlParameter("@City", request.ShippingAddress.City));
            command.Parameters.Add(new SqlParameter("@State", request.ShippingAddress.State));
            command.Parameters.Add(new SqlParameter("@PostalCode", request.ShippingAddress.PostalCode));
            command.Parameters.Add(new SqlParameter("@CountryId", countryId));

            command.Parameters.Add(new SqlParameter("@PlanId", request.PlanId));

            // These values should be calculated/validated on the server.
            command.Parameters.Add(new SqlParameter("@IssueDate", DateTime.Today));
            command.Parameters.Add(new SqlParameter("@ExpiryDate", DateTime.Today.AddYears(1)));

            command.Parameters.Add(new SqlParameter("@Amount", amount));
            command.Parameters.Add(new SqlParameter("@CurrencyCode", "INR"));
            command.Parameters.Add(new SqlParameter("@PaymentMethod", DBNull.Value));
            command.Parameters.Add(new SqlParameter("@OrderID", request.OrderId));
            command.Parameters.Add(new SqlParameter("@SubscriberId", request.SubscriberId));
            //var subscriberIdParam = new SqlParameter("@SubscriberId", SqlDbType.Int)
            //{
            //    Direction = ParameterDirection.Output
            //};

            var addressIdParam = new SqlParameter("@AddressId", SqlDbType.Int)
            {
                Direction = ParameterDirection.Output
            };

            var subscriptionIdParam = new SqlParameter("@SubscriptionId", SqlDbType.Int)
            {
                Direction = ParameterDirection.Output
            };

            var paymentRecordIdParam = new SqlParameter("@PaymentRecordId", SqlDbType.Int)
            {
                Direction = ParameterDirection.Output
            };

            //command.Parameters.Add(subscriberIdParam);
            command.Parameters.Add(addressIdParam);
            command.Parameters.Add(subscriptionIdParam);
            command.Parameters.Add(paymentRecordIdParam);

            bool openedConnection = connection.State != ConnectionState.Open;

            try
            {
                if (openedConnection)
                    await connection.OpenAsync();

                await command.ExecuteNonQueryAsync();

                //result.SubscriberId = (int)subscriberIdParam.Value;
                result.AddressId = (int)addressIdParam.Value;
                result.SubscriptionId = (int)subscriptionIdParam.Value;
                result.PaymentRecordId = (int)paymentRecordIdParam.Value;

                return result;
            }
            finally
            {
                if (openedConnection)
                    await connection.CloseAsync();

            }
        }
        private async Task UpdateRazorpayOrderIdAsync(
    int paymentRecordId,
    string razorpayOrderId)
        {
            var connection = _dbContext.Database.GetDbConnection();

            await using var command = connection.CreateCommand();

            command.CommandText = "dbo.UpdateRazorpayOrderId";
            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.Add(new SqlParameter(
                "@PaymentRecordId", SqlDbType.Int)
            {
                Value = paymentRecordId
            });

            command.Parameters.Add(new SqlParameter(
                "@RazorpayOrderId", SqlDbType.NVarChar, 100)
            {
                Value = razorpayOrderId
            });

            bool openedConnection = connection.State != ConnectionState.Open;

            try
            {
                if (openedConnection)
                    await connection.OpenAsync();

                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                if (openedConnection)
                    await connection.CloseAsync();
            }
        }
        private async Task<RazorpayPaymentDetails> GetPaymentAsync(
    string paymentId)
        {
            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes(
                    $"{_options.KeyId}:{_options.KeySecret}"
                )
            );

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://api.razorpay.com/v1/payments/{Uri.EscapeDataString(paymentId)}"
            );

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Basic", credentials);

            using var response = await _httpClient.SendAsync(request);

            var responseContent =
                await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(
                    $"Razorpay payment fetch failed: {responseContent}"
                );
            }

            return JsonSerializer.Deserialize<RazorpayPaymentDetails>(
                responseContent,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }
            ) ?? throw new Exception("Unable to retrieve payment details.");
        }


        // POST: /api/payment/initiate
        [HttpPost("initiate")]
        public async Task<IActionResult> InitiatePayment([FromBody] CreateOrderRequest req) //InitiateRequest
        {
            var o = _ccAvenueOptions.Value;
            if (req.Amount <= 0)
                return BadRequest(new { error = "Amount must be > 0" });

            var orderId = $"ORD{DateTime.UtcNow:yyyyMMddHHmmssfff}";

            // CCAvenue parses name=value&name=value, so strip & and = from user input
            static string Clean(string? s) => (s ?? "").Replace("&", " ").Replace("=", " ").Trim();

            var fields = new List<KeyValuePair<string, string>>
            {
                new("merchant_id", o.MerchantId),
                new("order_id", orderId),
                new("currency", o.Currency),
                new("amount", req.Amount.ToString("0.00", CultureInfo.InvariantCulture)),
                new("redirect_url", o.ResponseUrl),
                new("cancel_url", o.ResponseUrl),
                new("language", "EN"),
                new("billing_name", Clean(req.ShippingAddress.FullName)),
                new("billing_email", Clean(req.ShippingAddress.Email)),
                new("billing_tel", Clean(req.ShippingAddress.Phone))
                //new("merchant_param1", req.Term + "")
            };

            var plain = string.Join("&", fields.Select(f => $"{f.Key}={f.Value}"));
            var encRequest = CcAvenueCrypto.Encrypt(plain, o.WorkingKey);

            decimal amount = await GetSubscriptionAmountAsync(req.PlanId);
            // 2. Resolve CountryId using your country table
            int countryId = 1; //await GetCountryIdAsync(request.CountryCode);
                               // req.Password = PasswordGenerator.GenerateStrongPassword(10);
                               // 3. Insert all subscription records


            var result = await _subscriberService.CreateMagazineSubscriberAsync(req.ShippingAddress);

            req.OrderId = orderId;
            req.SubscriberId = result.SubscriberId;
            var subscription = await CreateMagazineSubscriptionAsync(
                req,
                amount,
                countryId);

            //// 5. Save Razorpay Order ID
            //await UpdateRazorpayOrderIdAsync(
            //    subscription.PaymentRecordId,
            //    orderId);

            return Ok(new
            {
                orderId,
                gatewayUrl = o.GatewayUrl,
                accessCode = o.AccessCode,
                encRequest
            });
        }
        private static bool IsPaid(string? s) =>
    s != null && new[] { "Success", "Successful", "Shipped" }
        .Contains(s, StringComparer.OrdinalIgnoreCase);
        // POST: /api/payment/response
        [HttpPost("response")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> HandlePaymentResponse()
        {
            var o = _ccAvenueOptions.Value;
            try
            {
                var form = await Request.ReadFormAsync();
                var encResp = form["encResp"].ToString();
                if (string.IsNullOrEmpty(encResp))
                    return Redirect($"{o.FrontendUrl}/result?order_status=Invalid&failure_message=Empty+response");

                var plain = CcAvenueCrypto.Decrypt(encResp, _ccAvenueOptions.Value.WorkingKey);
                //_logger.LogInformation("CCAvenue response: {Plain}", plain);

                var data = plain.Split('&', StringSplitOptions.RemoveEmptyEntries)
                    .Select(p => p.Split('=', 2))
                    .ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "");

                string G(string k) => Uri.EscapeDataString(data.GetValueOrDefault(k, ""));

                // NOTE: in production, confirm final status server-side via CCAvenue's Order Status API
                // and update your DB here. Never trust only the browser redirect.
                var orderId = data.GetValueOrDefault("order_id", "");
                var status = data.GetValueOrDefault("order_status", "");
                var trackingId = data.GetValueOrDefault("tracking_id", "");
                var paidAmount = data.GetValueOrDefault("amount", "");
                bool bSignatureVerified = false;
                // Confirm with CCAvenue before telling the customer it succeeded
               /* if (IsPaid(status))
                {
                    try
                    {
                        var verified = await _statusService.GetOrderStatusAsync(orderId, trackingId);
                        var verifiedStatus = verified.TryGetValue("order_status", out var el) ? el.GetString() : null;
                        if (!IsPaid(verifiedStatus)) status = "Unverified";
                        else
                        {
                            bSignatureVerified = true;
                        }

                    }
                    catch (Exception ex)
                    {
                        //_logger.LogError(ex, "Order status verification failed for {OrderId}", orderId);
                        status = "Pending";
                    }
                }*/

                var paymentRecord = await GetPaymentRecordByOrderIdAsync(
        orderId);

                // For SubscriberId to check Password empty
                var subscriber = await _dbContext.subscription.FirstOrDefaultAsync(s => s.subscription_id == paymentRecord.subscription_id);
                var subscriberDetails = await _dbContext.subscriber.FirstOrDefaultAsync(s => s.subscriber_id == subscriber.subscriber_id);
                string encryptedPassword = string.Empty; string SubscriberPassword = string.Empty;
                if (subscriberDetails != null && string.IsNullOrWhiteSpace(subscriberDetails.password) && IsPaid(status))
                {
                    SubscriberPassword = PasswordGenerator.GenerateStrongPassword(10);
                    encryptedPassword = PasswordHashHandler.HashPassword(SubscriberPassword);
                    // Update password in subscriber table
                    subscriberDetails.password = encryptedPassword;
                    _dbContext.subscriber.Update(subscriberDetails);
                    await _dbContext.SaveChangesAsync();
                    await _emailService.SendUserLoginCredentialsEmailAsync(new ContactUsRequest
                    {
                        FullName = subscriberDetails.subscriber_name,
                        Email = subscriberDetails.email,
                        Password = SubscriberPassword,
                        Message = $"Your subscription has been activated. Your login credentials are provided below."
                    });
                }
                // Need to check here if password is empty then generate password and update in subscriber table and send email and sms to subscriber with login credentials
                await UpdateSubscriptionPaymentAsync(
                     paymentRecord.subscription_payment_id,
                       G("tracking_id"),
                      G("order_status"),
                      G("payment_mode"),
                       true
                    );
                if (IsPaid(status))
                {
                    var emailDetails = await GetSubscriptionEmailDetailsAsync(
                        paymentRecord.subscription_payment_id);

                    if (emailDetails != null)
                    {
                        try
                        {
                            await _emailService.SendSubscriptionPaymentEmailAsync(emailDetails);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Subscription confirmation email failed: {ex.Message}");
                        }
                    }
                    if (emailDetails != null && !string.IsNullOrWhiteSpace(emailDetails.Mobile))
                    {
                        try
                        {
                            await _smsService.SendSmsViaQueryAsync(
                                Subscriber: emailDetails.SubscriberName,
                                OrderNo: emailDetails.OrderId,
                                subscriptionPlan: emailDetails.Edition + "-" + emailDetails.PlanName,
                                Amount: emailDetails.TotalAmount.ToString(),
                                mobileNumber: emailDetails.Mobile);
                        }
                        catch (Exception ex)
                        {
                            // Log SMS error but don't fail the entire flow
                            Console.WriteLine($"SMS sending failed: {ex.Message}");
                        }
                    }
                }
                var qs = $"order_id={G("order_id")}&order_status={G("order_status")}&tracking_id={G("tracking_id")}" +
                         $"&bank_ref_no={G("bank_ref_no")}&amount={G("amount")}&payment_mode={G("payment_mode")}" +
                         $"&failure_message={G("failure_message")}&status_message={G("status_message")}";
                return Redirect($"{o.FrontendUrl}/subscription?{qs}");
                //return Ok(new
                //{
                //    success = true,
                //    message = "Payment signature verified successfully.",
                //    orderId = G("order_id"),
                //    paymentId = G("tracking_id")
                //});
            }
            catch (Exception ex)
            {
                //_logger.LogError(ex, "Error processing payment response");
                return Redirect($"{o.FrontendUrl}/subscription?order_status=Error&failure_message=Processing+error");
            }
        }

        [HttpPost("create-order")]
        public async Task<IActionResult> CreateOrder(
        [FromBody] CreateOrderRequest request)
        {
            if (request == null)
                return BadRequest("Invalid request.");
            try
            {
                decimal amount = await GetSubscriptionAmountAsync(request.PlanId);
                // 2. Resolve CountryId using your country table
                int countryId = 1; //await GetCountryIdAsync(request.CountryCode);

                // 3. Insert all subscription records
                var subscription = await CreateMagazineSubscriptionAsync(
                    request,
                    amount,
                    countryId);

                var order = await _razorpay.CreateOrderAsync(request);

                // Get Razorpay Order ID
                string? razorpayOrderId = order.GetProperty("id").GetString();

                if (string.IsNullOrWhiteSpace(razorpayOrderId))
                {
                    throw new Exception("Razorpay Order ID was not returned.");
                }

                // 5. Save Razorpay Order ID
                await UpdateRazorpayOrderIdAsync(
                    subscription.PaymentRecordId,
                    razorpayOrderId);
                return Ok(new
                {
                    orderId = order.GetProperty("id").GetString(),
                    amount = order.GetProperty("amount").GetInt32(),
                    currency = order.GetProperty("currency").GetString(),
                    keyId = _options.KeyId
                });
            }
            catch (Exception ex)
            {
                // Log ex using ILogger
                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to create subscription payment order."
                });
            }
        }
        private async Task UpdateSubscriptionPaymentAsync(
    int paymentRecordId,
    string razorpayPaymentId,
    string paymentStatus,
    string? paymentMethod,
    bool signatureVerified)
        {
            var connection = _dbContext.Database.GetDbConnection();

            await using var command = connection.CreateCommand();

            command.CommandText = "dbo.UpdateSubscriptionPayment";
            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.Add(new SqlParameter(
                "@PaymentRecordId", SqlDbType.Int)
            {
                Value = paymentRecordId
            });
            //command.Parameters.Add(new SqlParameter(
            // "@SubscriberPassword", SqlDbType.NVarChar, 150)
            //{
            //    Value = subscriberPassword
            //});
            command.Parameters.Add(new SqlParameter(
                "@RazorpayPaymentId", SqlDbType.NVarChar, 100)
            {
                Value = razorpayPaymentId
            });

            command.Parameters.Add(new SqlParameter(
                "@PaymentStatus", SqlDbType.VarChar, 30)
            {
                Value = paymentStatus
            });

            command.Parameters.Add(new SqlParameter(
                "@PaymentMethod", SqlDbType.VarChar, 50)
            {
                Value = (object?)paymentMethod ?? DBNull.Value
            });

            command.Parameters.Add(new SqlParameter(
                "@SignatureVerified", SqlDbType.Bit)
            {
                Value = signatureVerified
            });

            bool openedConnection =
                connection.State != ConnectionState.Open;

            try
            {
                if (openedConnection)
                    await connection.OpenAsync();

                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                if (openedConnection)
                    await connection.CloseAsync();
            }
        }

        [HttpPost("verify")]
        public async Task<IActionResult> VerifyPayment(
        [FromBody] VerifyPaymentRequest request)
        {
            try
            {
                // 1. Verify Razorpay signature
                var isValid = _razorpay.VerifyPaymentSignature(
            request.OrderId,
            request.PaymentId,
            request.Signature
        );

                if (!isValid)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Payment signature verification failed."
                    });
                }
                // 2. Get our payment record using Razorpay Order ID
                var paymentRecord = await GetPaymentRecordByOrderIdAsync(
           request.OrderId);

                if (paymentRecord == null)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Payment record not found."
                    });
                }

                // 3. Fetch actual payment details from Razorpay
                var payment = await GetPaymentAsync(
                    request.PaymentId);

                if (string.IsNullOrWhiteSpace(payment.OrderId))
                {
                    throw new Exception("Razorpay payment response does not contain Order ID.");
                }

                // 4. Validate order ID
                if (payment.OrderId != request.OrderId)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Payment Order ID mismatch."
                    });
                }

                // 5. Validate amount (Razorpay amount is in paise)
                long expectedAmountPaise = decimal.ToInt64(
                    paymentRecord.Amount * 100);

                if (payment.Amount != expectedAmountPaise)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Payment amount mismatch."
                    });
                }

                // 6. Validate currency
                if (!string.Equals(
                    payment.Currency,
                    paymentRecord.CurrencyCode,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Payment currency mismatch."
                    });
                }

                // 7. Update payment and subscription status
                string paymentStatus = payment.Status.ToLowerInvariant();

                await UpdateSubscriptionPaymentAsync(
                    paymentRecord.subscription_payment_id,
                    request.PaymentId,
                    paymentStatus,
                    payment.Method,
                    true
                );

                var emailDetails = await GetSubscriptionEmailDetailsAsync(
        paymentRecord.subscription_payment_id);

                if (emailDetails != null)
                {
                    try
                    {
                        await _emailService.SendSubscriptionPaymentEmailAsync(
                            emailDetails);
                    }
                    catch (Exception ex)
                    {
                        //_logger.LogError(ex,
                        //    "Subscription confirmation email failed for OrderId: {OrderId}",
                        //    request.OrderId);
                    }
                }
                // 8. Return result
                if (paymentStatus != "captured")
                {
                    return Ok(new
                    {
                        success = false,
                        message = $"Payment status: {paymentStatus}. Subscription is not activated.",
                        orderId = request.OrderId,
                        paymentId = request.PaymentId
                    });
                }

                return Ok(new
                {
                    success = true,
                    message = "Payment signature verified successfully.",
                    orderId = request.OrderId,
                    paymentId = request.PaymentId
                });
            }
            catch (Exception ex)
            {
                // Log exception using ILogger
                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to verify payment."
                });
            }
        }
        private async Task<decimal> GetSubscriptionAmountAsync(int planId)
        {
            var plan = await _dbContext.planprice
                .FirstOrDefaultAsync(x => x.planpriceid == planId);

            if (plan == null)
                throw new Exception("Subscription plan not found.");

            return plan.price + plan.courier_price;
        }

        private async Task<SubscriptionPayment> GetPaymentRecordByOrderIdAsync(string? orderId)
        {
            var paymentRecord = await _dbContext.subscription_payment
                .FirstOrDefaultAsync(x => x.RazorpayOrderId == orderId);

            if (paymentRecord == null)
                throw new Exception("Payment record not found.");

            return paymentRecord;
        }
        private async Task<SubscriptionPaymentEmailRequest> GetSubscriptionEmailDetailsAsync(int? subscriptionPaymentId, CancellationToken cancellationToken = default)
        {

            var sql = @"
   select sb.subscriber_name SubscriberName,sb.email Email,plan_name PlanName,M.title Edition,durationmonths SubscriptionTerm,
PP.price SubscriptionAmount,PP.courier_price as CourierCharges,0 ProcessingFee,0 GstAmount,  
SP.Amount TotalAmount,RazorpayPaymentId PaymentId,RazorpayOrderId OrderId,issue_date StartDate,expirydate EndDate,mobile Mobile
from subscription_payment SP
INNER JOIN subscription S ON SP.subscription_id = S.subscription_id
INNER JOIN subscription_plan SBP ON S.plan_id = SBP.plan_Id
INNER JOIN subscriber sb ON s.subscriber_id = sb.subscriber_id
INNER JOIN subscriber_address SBR ON S.address_id = SBR.address_id
INNER JOIN PlanPrice PP ON S.plan_id = PP.plan_id and PP.country_id =SBR.country_id
INNER JOIN magazine M ON SBP.magazine_id = M.magazine_id
WHERE SP.subscription_payment_id =" + subscriptionPaymentId;


            SubscriptionPaymentEmailRequest? emailDetails = null;

            await using (var connection = new SqlConnection(_dbContext.Database.GetDbConnection().ConnectionString))
            {
                await connection.OpenAsync(cancellationToken);

                await using (var command = new SqlCommand(sql, connection))
                {
                    //command.Parameters.Add("@OrderId", SqlDbType.VarChar, 100)
                    //    .Value = request.OrderId;

                    await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
                    {
                        if (await reader.ReadAsync(cancellationToken))
                        {
                            emailDetails = new SubscriptionPaymentEmailRequest
                            {
                                SubscriberName = reader["SubscriberName"]?.ToString() ?? "",
                                Email = reader["Email"]?.ToString() ?? "",
                                PlanName = reader["PlanName"]?.ToString() ?? "",
                                Edition = reader["Edition"]?.ToString() ?? "",
                                SubscriptionTerm = reader["SubscriptionTerm"]?.ToString() ?? "",

                                SubscriptionAmount = Convert.ToDecimal(reader["SubscriptionAmount"]),
                                CourierCharges = Convert.ToDecimal(reader["CourierCharges"]),
                                ProcessingFee = Convert.ToDecimal(reader["ProcessingFee"]),
                                GstAmount = Convert.ToDecimal(reader["GstAmount"]),
                                TotalAmount = Convert.ToDecimal(reader["TotalAmount"]),

                                PaymentId = reader["PaymentId"]?.ToString() ?? "",
                                OrderId = reader["OrderId"]?.ToString() ?? "",

                                StartDate = reader["StartDate"] == DBNull.Value
                                    ? null
                                    : Convert.ToDateTime(reader["StartDate"]),

                                EndDate = reader["EndDate"] == DBNull.Value
                                    ? null
                                    : Convert.ToDateTime(reader["EndDate"]),

                                Mobile = reader["Mobile"]?.ToString() ?? ""
                            };

                        }
                    }
                }
            }
            return emailDetails;
        }

        public class CreateMagazineSubscriptionResult
        {
            public int SubscriberId { get; set; }
            public int AddressId { get; set; }
            public int SubscriptionId { get; set; }
            public int PaymentRecordId { get; set; }
        }


        public class VerifyPaymentRequest
        {
            public string OrderId { get; set; } = string.Empty;
            public string PaymentId { get; set; } = string.Empty;
            public string Signature { get; set; } = string.Empty;
        }
        public class RazorpayPaymentDetails
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = "";

            [JsonPropertyName("order_id")]
            public string OrderId { get; set; } = "";

            [JsonPropertyName("amount")]
            public long Amount { get; set; }

            [JsonPropertyName("currency")]
            public string Currency { get; set; } = "";

            [JsonPropertyName("status")]
            public string Status { get; set; } = "";

            [JsonPropertyName("method")]
            public string Method { get; set; } = "";
        }
        public record InitiateRequest(decimal Amount, string? Name, string? Email, string? Phone, int PlanId);

        public class CcAvenueOptions
        {
            public string MerchantId { get; set; } = "";
            public string AccessCode { get; set; } = "";
            public string WorkingKey { get; set; } = "";
            public string GatewayUrl { get; set; } = "";
            public string Currency { get; set; } = "INR";
            public string ResponseUrl { get; set; } = "";
            public string FrontendUrl { get; set; } = "";
            public string StatusApiUrl { get; set; } = "";

        }

    }
}

