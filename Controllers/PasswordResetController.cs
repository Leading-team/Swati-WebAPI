using Microsoft.AspNetCore.Mvc;
using SWWebAPI.Data;
using SWWebAPI.Interfaces;
using SWWebAPI.Services;
using SWWebAPI.Models;

namespace SWWebAPI.Controllers
{
    [Route("api/subscriber")]
    [ApiController]
    public class PasswordResetController : ControllerBase
    {
        private readonly ApplicationDbContext dbContext;
        private readonly IPasswordResetService _service;
        public PasswordResetController(ApplicationDbContext dbContext, IPasswordResetService service)
        {
            this.dbContext = dbContext;
            _service = service;
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            try
            {
                await _service.ForgotPasswordAsync(request);

                return Ok(new
                {
                    success = true,
                    message = "If your email is registered, you will receive a password reset link."
                });
            }
            catch (Exception ex)
            {
                // Log exception using ILogger in production.
                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to process your request."
                });
            }
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword(
            [FromBody] ResetPasswordRequest request)
        {
            try
            {
                await _service.ResetPasswordAsync(request);

                return Ok(new
                {
                    success = true,
                    message = "Password updated successfully."
                });
            }
            catch (Exception ex)
            {
                if (ex.Message == "Reset link is invalid or expired." ||
                    ex.Message == "Invalid reset token.")
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = ex.Message
                    });
                }

                if (ex.Message == "Passwords do not match." ||
                    ex.Message.Contains("Password must"))
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = ex.Message
                    });
                }

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to reset password."
                });
            }
        }
    }
        }