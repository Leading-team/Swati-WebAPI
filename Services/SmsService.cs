using Microsoft.Extensions.Options;
using SWWebAPI.Models.Entities;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SWWebAPI.Services
{
    public class SmsService 
    {
        private readonly HttpClient _httpClient;
        private readonly SMSSettings _settings;
        public SmsService(HttpClient httpClient, IOptions<SMSSettings> options)
        {
            _httpClient = httpClient;
            _settings = options.Value; 
        }
        public async Task SendSmsViaQueryAsync(string Subscriber, string OrderNo,string subscriptionPlan,string Amount, string mobileNumber)
        {
            string url = "https://iqsms.airtel.in/api/v1/send-prepaid-sms";
            //var message = $"Dear {Subscriber}, Your subscription to Swati Publications has been confirmed. Order ID: {OrderNo} | Plan: {subscriptionPlan} | Amount: Rs.{Amount}. Thank you for choosing Swati Publications!";
            var payload = new
            {
                customerId = _settings.CustomerId,
                destinationAddress = new[] { mobileNumber },//, "8121869815","9959813075","9346084848","8331069445","9666607642","8978357907","8328164048","9494620669","7569226447"},
                workflowId = _settings.WorkflowId,
                message = "Dear " + Subscriber + ", Thank you for subscribing to Swati Publications! 📚 Your book subscription order has been successfully placed. Order Details: Order ID: " + OrderNo + " Subscription Plan: " + subscriptionPlan + " Amount: " + Amount + " We truly appreciate your support and look forward to bringing you wonderful reading experiences. Thank you for choosing Swati Publications! – Swati Publications",
                messageType = "SERVICE_IMPLICIT",
                dltTemplateId = _settings.DltTemplateId,
                sourceAddress = _settings.SourceAddress,
                entityId = _settings.EntityId
            };


            try
            {
                string jsonPayload = JsonSerializer.Serialize(payload);
                using (HttpClient client = new HttpClient())
                {
                    // Basic Authentication
                    string credentials = Convert.ToBase64String(
                        Encoding.ASCII.GetBytes($"{_settings.UserName}:{_settings.Password}")
                    );

                    client.DefaultRequestHeaders.Authorization =
                        new AuthenticationHeaderValue("Basic", credentials);

                    client.DefaultRequestHeaders.Accept.Add(
                        new MediaTypeWithQualityHeaderValue("application/json")
                    );

                    // JSON content
                    var content = new StringContent(
                        jsonPayload,
                        Encoding.UTF8,
                        "application/json"
                    );

                    // API call
                    HttpResponseMessage response =
                        await client.PostAsync(url, content);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception occurred: {ex.Message}");
            }
        }
   
}
}
