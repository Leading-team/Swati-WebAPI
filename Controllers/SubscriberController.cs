using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SWWebAPI.Data;
using SWWebAPI.Handler;
using SWWebAPI.Models;
using SWWebAPI.Models.Entities;
using SWWebAPI.Services;
using System.Data;
using static SWWebAPI.Controllers.PaymentController;

namespace SWWebAPI.Controllers
{
    [Route("api/subscriber")]
    [ApiController]
    public class SubscriberController : ControllerBase
    {
        private readonly ApplicationDbContext dbContext;
        private readonly ISubscriberService _subscriberService;
        private readonly IEmailService _emailService;

        public SubscriberController(ApplicationDbContext dbContext, ISubscriberService subscriberService, IEmailService emailService)
        {
            this.dbContext = dbContext;
            _subscriberService = subscriberService;
            _emailService = emailService;
        }
        [HttpPost("VerifySubscriberLogin")]
        public IActionResult VerifySubscriberLogin([FromBody] VerifySubscriberLoginDto loginDto)
        {
            // Validate input parameters
            if (string.IsNullOrWhiteSpace(loginDto?.password))
            {
                return BadRequest(new
                {
                    status = "error",
                    message = "Password is required"
                });
            }

            // Check if either subscriber_name or email is provided
            if (string.IsNullOrWhiteSpace(loginDto.subscriber_name) &&
                string.IsNullOrWhiteSpace(loginDto.email))
            {
                return BadRequest(new
                {
                    status = "error",
                    message = "Either subscriber_name or email is required"
                });
            }

            // Find subscriber by name or email
            subscriber? subscriber = null;  // Make it nullable with '?'

            //if (!string.IsNullOrWhiteSpace(loginDto.subscriber_name))
            //{
            //    subscriber = this.dbContext.subscriber.FirstOrDefault(s =>
            //        s.subscriber_name == loginDto.subscriber_name);
            //}
            //else 
            if (!string.IsNullOrWhiteSpace(loginDto.email))
            {
                subscriber = dbContext.subscriber.FirstOrDefault(s =>
                    s.email == loginDto.email);
            }

            if (subscriber is null)
            {
                return Unauthorized(new
                {
                    status = "failed",
                    message = "Invalid subscriber credentials"
                });
            }

            // Verify encrypted password using PasswordHashHandler
            if (!PasswordHashHandler.VerifyPassword(loginDto.password, subscriber.password))
            {
                return Unauthorized(new
                {
                    status = "failed",
                    message = "Invalid password"
                });
            }

            // Check if subscription is still valid (optional)
            //if (subscriber.expirydate < DateTime.Now)
            //{
            //    return Unauthorized(new
            //    {
            //        status = "expired",
            //        message = "Subscription has expired",
            //        expiryDate = subscriber.expirydate
            //    });
            //}

            return Ok(new
            {
                status = "success",
                message = "Login verified successfully",
                subscriber_id = subscriber.subscriber_id,
                subscriber_name = subscriber.subscriber_name,
                email = subscriber.email
            });
        }
        [HttpGet("GetAllSubscribers")]
        public IActionResult GetAllSubscribers()
        {
            return Ok(this.dbContext.subscriber.ToList());

        }
        [HttpPost("AddNewSubscriber")]
        public async Task<IActionResult> CreateMagazineSubscriberAsync(
          ShippingAddressRequest request)
        {
            var result = await _subscriberService.CreateMagazineSubscriberAsync(request);
            return Ok(result);

            /*int SubscriberId = 0;
            bool IsExistingSubscriber = false;
            var connection = this.dbContext.Database.GetDbConnection();

            await using var command = connection.CreateCommand();

            command.CommandText = "dbo.CreateNewSubscriber";
            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.Add(new SqlParameter("@FullName", request.FullName));
            // Encrypt the password using PasswordHashHandler
            var encryptedPassword = PasswordHashHandler.HashPassword(request.Password);
            command.Parameters.Add(new SqlParameter("@Password", encryptedPassword));
            command.Parameters.Add(new SqlParameter("@Email",
                (object?)request.Email ?? DBNull.Value));
            command.Parameters.Add(new SqlParameter("@Mobile", request.Phone));

            command.Parameters.Add(new SqlParameter("@Address", request.Address));
            command.Parameters.Add(new SqlParameter("@City", request.City));
            command.Parameters.Add(new SqlParameter("@State", request.State));
            command.Parameters.Add(new SqlParameter("@PostalCode", request.PostalCode));
            command.Parameters.Add(new SqlParameter("@CountryId", request.CountryId));

            var subscriberIdParam = new SqlParameter("@SubscriberId", SqlDbType.Int)
            {
                Direction = ParameterDirection.Output
            };

            command.Parameters.Add(subscriberIdParam);
            var subscriberExistsParam = new SqlParameter("@IsExisting", SqlDbType.Bit)
            {
                Direction = ParameterDirection.Output
            };
            command.Parameters.Add(subscriberExistsParam);


            bool openedConnection = connection.State != ConnectionState.Open;

            try
            {
                if (openedConnection)
                    await connection.OpenAsync();

                await command.ExecuteNonQueryAsync();

                SubscriberId = (int)subscriberIdParam.Value;
                IsExistingSubscriber = (bool)subscriberExistsParam.Value;
                return Ok(new
                {
                    subscriberId = SubscriberId,
                    isExisting = IsExistingSubscriber
                });
            }
            catch(SqlException ex)
            {
                return Ok(new
                {
                    subscriberId = -1,
                    isExisting = IsExistingSubscriber
                });
                // Log the exception (ex) as needed
                //throw new Exception("An error occurred while creating the magazine subscription.", ex);
            }
            finally
            {
                if (openedConnection)
                    await connection.CloseAsync();

            }*/
        }
        /* [HttpPost("AddSubscriber")]
         public IActionResult AddSubscriber(AddSubscriberDto addSubscriberDto)
         {
             var subscriberEntity = new subscribers()
             {
                 subscriber_name = addSubscriberDto.subscriber_name,
                 plan_id = addSubscriberDto.plan_id,
                 issuedate = addSubscriberDto.issuedate,
                 expirydate = addSubscriberDto.expirydate,
                 address1 = addSubscriberDto.address1,
                 address2 = addSubscriberDto?.address2,
                 address3 = addSubscriberDto?.address3,
                 state = addSubscriberDto.state,
                 pincode = addSubscriberDto.pincode,
                 mobilenumber = addSubscriberDto.mobilenumber

             };
             dbContext.subscribers.Add(subscriberEntity);
             dbContext.SaveChanges();
             return Ok(subscriberEntity);
         }*/
        [HttpPut("UpdateSubscriber")]
        public IActionResult UpdateSubscriber(int subscriber_id, UpdateSubscriberDto updateSubscriberDto)
        {
            var subscriber = this.dbContext.subscribers.Find(subscriber_id);
            if (subscriber is null)
            {
                return NotFound();
            }
            subscriber.subscriber_name = updateSubscriberDto.subscriber_name;
            subscriber.expirydate = updateSubscriberDto.expirydate;
            subscriber.address1 = updateSubscriberDto.address1;
            subscriber.address2 = updateSubscriberDto.address2;
            subscriber.address3 = updateSubscriberDto.address3;
            subscriber.mobilenumber = updateSubscriberDto.mobilenumber;
            subscriber.state = updateSubscriberDto.state;
            subscriber.pincode = updateSubscriberDto.pincode;
            this.dbContext.SaveChanges();
            return Ok(subscriber);
        }

       // [HttpPost("ForgotPassword")]
        //public async Task<IActionResult> ForgotPassword(string email)
        //{
        //   // var subscriber = this.dbContext.subscriber.Find(email);
        //    var subscriberDetails = await this.dbContext.subscriber.FirstOrDefaultAsync(s => s.email == email);
        //    if (subscriberDetails is null)
        //    {
        //        return NotFound();
        //    }

        //    if (subscriberDetails != null )
        //    {
        //        string SubscriberPassword = PasswordGenerator.GenerateStrongPassword(10);
        //        string encryptedPassword = PasswordHashHandler.HashPassword(SubscriberPassword);
        //        // Update password in subscriber table
        //        subscriberDetails.password = encryptedPassword;
        //        dbContext.subscriber.Update(subscriberDetails);
        //        await dbContext.SaveChangesAsync();
        //        // Generate a cryptographically secure token.
        //        var randomBytes = System.Security.Cryptography
        //            .RandomNumberGenerator.GetBytes(32);

        //        string token = Convert.ToBase64String(randomBytes)
        //            .TrimEnd('=')
        //            .Replace('+', '-')
        //            .Replace('/', '_');

        //        // Store only the hash of the token in your database.
        //        string tokenHash = Convert.ToHexString(
        //            System.Security.Cryptography.SHA256.HashData(
        //                System.Text.Encoding.UTF8.GetBytes(token)));

        //        // TODO: Save tokenHash, subscriber_id, expiry and IsUsed
        //        // in your PasswordResetTokens table.
        //        // ExpiryDate = DateTime.UtcNow.AddDays(1)

        //        string resetLink =
        //            $"https://swatipublication.com/reset-password?token=" +
        //            Uri.EscapeDataString(token);

        //        await _emailService.SendPasswordResetEmailAsync(new PasswordResetEmailRequest
        //        {
        //            FullName = subscriberDetails.subscriber_name,
        //            Email = subscriberDetails.email,
        //            ResetLink = resetLink
        //        });
        //    }
        //    return Ok();

        //}
    
    }
}
