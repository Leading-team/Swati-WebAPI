using System.Text;
using System.Text.Json;

namespace SWWebAPI.Services
{
    public class SmsService
    {
        private readonly HttpClient _httpClient;
        public SmsService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }
        public async Task SendSmsViaQueryAsync(string userName, string password, string mobileNumber, string messageContent)
        {
            // Encode message content to handle spaces and special characters safely
            string encodedMessage = Uri.EscapeDataString(messageContent);

            // Typical Indian SMS Gateway API structure
            string url = $"https://airteliq.com" +
                         $"?username={userName}" +
                         $"?password={password}" +
                         $"&to={mobileNumber}" +
                         $"&message={encodedMessage}" +
                         $"&senderid=YOUR_DLT_SENDER_ID" +
                         $"&route=transactional";

            try
            {
                HttpResponseMessage response = await _httpClient.GetAsync(url);
                string responseText = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"SMS API Called Successfully. Response: {responseText}");
                }
                else
                {
                    Console.WriteLine($"Error HTTP Status: {response.StatusCode}. Details: {responseText}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception occurred: {ex.Message}");
            }
        }
   
}
}
