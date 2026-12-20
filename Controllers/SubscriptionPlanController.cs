using Azure.Storage.Blobs;
using Azure.Storage.Sas;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SWWebAPI.Data;
using SWWebAPI.Models;
using SWWebAPI.Models.Entities;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SWWebAPI.Controllers
{
    [Route("api/subscriptionplan")]
    [ApiController]
    public class SubscriptionPlanController : ControllerBase
    {
        private readonly ApplicationDbContext dbContext;
        private readonly IConfiguration _configuration;
        public SubscriptionPlanController(ApplicationDbContext dbContext, IConfiguration configuration)
        {
            this.dbContext = dbContext;
            _configuration = configuration;
        }
        [HttpGet("GetSubscriberSubscriptionPlan/{subscriberId}")]
        public async Task<IActionResult> GetSubscriberSubscriptionPlan(int subscriberId)
        {
            try
            {
                if (subscriberId <= 0)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Invalid subscriber ID"
                    });
                }

                var connection = this.dbContext.Database.GetDbConnection();
                await using var command = connection.CreateCommand();

                command.CommandText = @"
            SELECT 
                SP.RazorpayOrderId AS OrderNo,
                SBP.plan_name + ' ' + L.description AS PlanName,ISNULL(SP.Amount, 0) AS Price,
                CONCAT(LTRIM(RTRIM((select Symbol from Country where currency=SP.CurrencyCode))), CONVERT(varchar(30), CAST(SP.Amount AS decimal(18, 2)))) AS PriceSymbol,
                SB.issue_date AS StartDate,
                CASE
                    WHEN SB.expirydate >= GETDATE() THEN N'Active'
                    ELSE N'Expired'
                END AS SubscriptionStatus,
                SB.expirydate AS ExpiryDate 
            FROM subscription SB
            INNER JOIN subscription_payment SP ON SB.subscription_id = SP.subscription_id
            INNER JOIN [dbo].[subscription_plan] SBP ON SB.plan_id = SBP.plan_id
            INNER JOIN [dbo].magazine M ON SBP.magazine_id = M.magazine_id
            INNER JOIN dbo.language L ON M.language_id = L.language_id
            WHERE SB.subscriber_id = @SubscriberId AND SP.paymentstatus = 'Captured'
            ORDER BY SB.issue_date DESC";

                command.CommandType = CommandType.Text;
                command.Parameters.Add(new SqlParameter("@SubscriberId", subscriberId));

                bool openedConnection = connection.State != ConnectionState.Open;

                try
                {
                    if (openedConnection)
                        await connection.OpenAsync();

                    var subscriptionPlans = new List<GetSubscriberSubscriptionPlanDto>();

                    await using (var reader = await command.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            subscriptionPlans.Add(new GetSubscriberSubscriptionPlanDto
                            {
                                OrderNo = reader["OrderNo"].ToString(),
                                PlanName = reader["PlanName"].ToString(),
                                StartDate = Convert.ToDateTime(reader["StartDate"]),
                                SubscriptionStatus = reader["SubscriptionStatus"].ToString(),
                                ExpiryDate = Convert.ToDateTime(reader["ExpiryDate"]),
                                Price = Convert.ToDecimal(reader["Price"]),
                                PriceSymbol = reader["PriceSymbol"].ToString()
                            });
                        }
                    }

                    if (subscriptionPlans.Count == 0)
                    {
                        return NotFound(new
                        {
                            success = false,
                            message = "No active subscription plans found for this subscriber"
                        });
                    }

                    return Ok(new
                    {
                        success = true,
                        data = subscriptionPlans,
                        count = subscriptionPlans.Count
                    });
                }
                catch (SqlException ex)
                {
                    return StatusCode(500, new
                    {
                        success = false,
                        message = "Database error occurred",
                        error = ex.Message
                    });
                }
                finally
                {
                    if (openedConnection)
                        await connection.CloseAsync();
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "An unexpected error occurred",
                    error = ex.Message
                });
            }
        }
        [HttpGet("GetAllSubscriptionPlans")]
        public async Task<IActionResult> GetAllSubscriptionPlans([FromQuery] int? CountryId, [FromQuery] int? LanguageId)
        {
            CountryId = CountryId ?? 1;
            LanguageId = LanguageId ?? 21; // Set your required default

            //if (!CountryId.HasValue || !LanguageId.HasValue)
            //    return BadRequest("CountryId and LanguageId are required.");

            try
            {
                string? storageConnectionString =
                _configuration.GetConnectionString("AzureBlobStorage");
                if (string.IsNullOrWhiteSpace(storageConnectionString))
                {
                    //_logger.LogError(
                    //    "AzureBlobStorage connection string is missing.");

                    return StatusCode(500, new
                    {
                        success = false,
                        message = "Storage configuration is unavailable."
                    });
                }
                string containerName = "swati-images";
                var containerClient =
                    new BlobContainerClient(storageConnectionString, containerName);

                string? ToUrl(string? blobName)
                {
                    if (string.IsNullOrWhiteSpace(blobName))
                        return string.Empty;

                    var blob = containerClient.GetBlobClient(blobName.Trim());

                    var sas = new BlobSasBuilder
                    {
                        BlobContainerName = containerClient.Name,
                        BlobName = blob.Name,
                        Resource = "b",
                        ExpiresOn = DateTimeOffset.UtcNow.AddMinutes(30)
                    };

                    sas.SetPermissions(BlobSasPermissions.Read);

                    return blob.GenerateSasUri(sas).ToString();
                }


                var json = new StringBuilder();
                var sql = @"
    SELECT
    m.Title,
    m.image_path as Image,
    JSON_QUERY((
        SELECT
           pp.planpriceid PlanPriceId,
           p.Plan_name PlanName,
            pp.Price,
             ISNULL(pp.courier_price, 0) Courier_Price,
           ISNULL(pp.international_price, 0) International_Price
        FROM Subscription_Plan p
        JOIN PlanPrice pp
            ON pp.Plan_Id = p.Plan_Id
        WHERE p.Magazine_Id = m.Magazine_Id
          AND pp.Country_Id = @CountryId
          AND p.Active = 1
          AND pp.EffectiveFrom <= CAST(GETDATE() AS DATE)
          AND (
              pp.EffectiveTo IS NULL
              OR pp.EffectiveTo >= CAST(GETDATE() AS DATE)
          )
        FOR JSON PATH
    )) AS Plans
FROM Magazine m
WHERE m.Active = 1 and language_id = @LanguageId
ORDER BY m.Magazine_Id
FOR JSON PATH;";
                var connection = dbContext.Database.GetDbConnection();
                var shouldClose = connection.State != System.Data.ConnectionState.Open;
                string jsonResult = "[]";
                try
                {
                    if (shouldClose)
                        await connection.OpenAsync();

                    await using var command = connection.CreateCommand();
                    command.CommandText = sql;

                    var countryParam = command.CreateParameter();
                    countryParam.ParameterName = "@CountryId";
                    countryParam.Value = CountryId;
                    command.Parameters.Add(countryParam);

                    var languageParam = command.CreateParameter();
                    languageParam.ParameterName = "@LanguageId";
                    languageParam.Value = LanguageId;
                    command.Parameters.Add(languageParam);

                    var jsonBuilder = new StringBuilder();

                    await using var reader = await command.ExecuteReaderAsync();

                    while (await reader.ReadAsync())
                    {
                        jsonBuilder.Append(reader.GetString(0));
                    }
                    var magazines = JsonNode.Parse(jsonBuilder.ToString()) as JsonArray
                    ?? new JsonArray();

                    foreach (var magazine in magazines)
                    {
                        if (magazine is not JsonObject magazineObject)
                            continue;

                        string imagePath = magazineObject["Image"]?.GetValue<string>();

                        magazineObject["Image"] = ToUrl(imagePath);
                    }

                    jsonResult = magazines.ToJsonString(
                        new JsonSerializerOptions
                        {
                            WriteIndented = false
                        });
                    jsonResult = jsonResult.Length > 0 ? jsonResult.ToString() : "[]";
                }
                catch (Exception ex)
                {

                }
                finally
                {
                    if (shouldClose)
                        await connection.CloseAsync();
                }
                return Content(jsonResult, "application/json");

            }
            catch (Azure.RequestFailedException ex)
            {
                //_logger.LogError(
                //    ex,
                //    "Azure Blob Storage error retrieving menu images. MenuId: {MenuId}",
                //    menuId);

                return StatusCode(502, new
                {
                    success = false,
                    message = "Unable to retrieve subscription images from storage."
                });
            }
            catch (Exception ex)
            {
                //_logger.LogError(
                //    ex,
                //    "Unexpected error retrieving menu sections. MenuId: {MenuId}",
                //    menuId);

                return StatusCode(500, new
                {
                    success = false,
                    message = "An unexpected error occurred while retrieving subscription plans."
                });
            }
            /* var conn = dbContext.Database.GetDbConnection();
             var wasClosed = conn.State == ConnectionState.Closed;
             if (wasClosed) await conn.OpenAsync();

             try
             {
                 await using var cmd = conn.CreateCommand();
                 cmd.CommandText = "dbo.GetAllSubscriptionPlans";
                 cmd.CommandType = CommandType.StoredProcedure;

                 //var pCountry = cmd.CreateParameter();
                 //pCountry.ParameterName = "@CountryId";
                 //pCountry.Value = countryId;
                 //cmd.Parameters.Add(pCountry);

                 //var pLang = cmd.CreateParameter();
                 //pLang.ParameterName = "@LanguageId";
                 //pLang.Value = (object?)languageId ?? DBNull.Value;
                 //cmd.Parameters.Add(pLang);

                 await using var reader = await cmd.ExecuteReaderAsync();
                 while (await reader.ReadAsync())
                 {
                     json.Append(reader.GetString(0));   // FOR JSON comes back in chunks of ~2 KB
                 }

             }
             catch (Microsoft.Data.SqlClient.SqlException ex)
             {
                 // Log database connection or SQL errors
                 return StatusCode(503, new
                 {
                     success = false,
                     message = "Unable to connect to the database. Please try again later."
                 });
             }
             finally
             {
                 if (wasClosed) await conn.CloseAsync();
             }

             // No rows come back when nothing matches, so return an empty array
             var result = json.Length == 0 ? "[]" : json.ToString();
             return Content(result, "application/json");*/
        }

        [HttpPost("AddSubscriptionPlan")]
        public IActionResult AddSubscriptionPlan(AddSubscriptionPlanDto addSubscriptionPlanDto)
        {
            var subscriptionEntity = new subscription_plan()
            {
                plan_name = addSubscriptionPlanDto.plan_name,
                created_by = addSubscriptionPlanDto.created_by,

            };
            //dbContext.subscription_plan.Add(subscriptionEntity);
            //dbContext.SaveChanges();
            return Ok(subscriptionEntity);
        }


    }
}
