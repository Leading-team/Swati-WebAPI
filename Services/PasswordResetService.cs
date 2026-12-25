using Microsoft.EntityFrameworkCore;
using SWWebAPI.Data;
using SWWebAPI.Handler;
using SWWebAPI.Interfaces;
using SWWebAPI.Models;
using SWWebAPI.Models.Entities;
using System.Security.Cryptography;
using System.Text;

namespace SWWebAPI.Services
{
    public class PasswordResetService : IPasswordResetService
    {
       
            private readonly ApplicationDbContext _context;
            private readonly IEmailService _emailService;
            private readonly IConfiguration _configuration;

            public PasswordResetService(
                ApplicationDbContext context,
                IEmailService emailService,
                IConfiguration configuration)
            {
                _context = context;
                _emailService = emailService;
                _configuration = configuration;
            }

            public async Task ForgotPasswordAsync(
                ForgotPasswordRequest request)
            {
                var subscriber = await _context.subscriber
                    .FirstOrDefaultAsync(x =>
                        x.email == request.Email);

                // Do not reveal whether the email exists.
                if (subscriber == null)
                    return;

                // Generate a cryptographically secure token.
                var tokenBytes = RandomNumberGenerator.GetBytes(32);

                var token = Convert.ToBase64String(tokenBytes)
                    .TrimEnd('=')
                    .Replace('+', '-')
                    .Replace('/', '_');

                // Store only SHA-256 hash.
                var tokenHash = Convert.ToHexString(
                    SHA256.HashData(
                        Encoding.UTF8.GetBytes(token)));

                var resetToken = new PasswordResetToken
                {
                    SubscriberId = subscriber.subscriber_id,
                    TokenHash = tokenHash,
                    CreatedDate = DateTime.UtcNow,
                    ExpiryDate = DateTime.UtcNow.AddMinutes(30),
                    IsUsed = false
                };

                _context.PasswordResetTokens.Add(resetToken);

                await _context.SaveChangesAsync();

                var frontendUrl = _configuration[
                    "FrontendSettings:BaseUrl"];

                var resetLink =
                    $"{frontendUrl}/reset-password?token=" +
                    Uri.EscapeDataString(token);

                await _emailService.SendPasswordResetEmailAsync(
                    new PasswordResetEmailRequest
                    {
                        FullName = subscriber.subscriber_name,
                        Email = subscriber.email,
                        ResetLink = resetLink
                    });
            }

            public async Task ResetPasswordAsync(
                ResetPasswordRequest request)
            {
                if (string.IsNullOrWhiteSpace(request.Token))
                    throw new Exception("Invalid reset token.");

                if (request.NewPassword != request.ConfirmPassword)
                    throw new Exception("Passwords do not match.");

                if (string.IsNullOrWhiteSpace(request.NewPassword) ||
                    request.NewPassword.Length < 8)
                    throw new Exception("Password must contain at least 8 characters.");

                var tokenHash = Convert.ToHexString(
                    SHA256.HashData(
                        Encoding.UTF8.GetBytes(request.Token)));

                var resetToken = await _context.PasswordResetTokens
                    .FirstOrDefaultAsync(x =>
                        x.TokenHash == tokenHash &&
                        !x.IsUsed &&
                        x.ExpiryDate > DateTime.UtcNow);

                if (resetToken == null)
                    throw new Exception("Reset link is invalid or expired.");

                var subscriber = await _context.subscriber
                    .FirstOrDefaultAsync(x =>
                        x.subscriber_id == resetToken.SubscriberId);

                if (subscriber == null)
                    throw new Exception("Subscriber not found.");

            // IMPORTANT:
            // Use exactly the same password hashing method
            // that your existing login functionality uses.
            string encryptedPassword = PasswordHashHandler.HashPassword(request.NewPassword);
            // Update password in subscriber table
            subscriber.password = encryptedPassword;
            //subscriber.Password =
            //        PasswordHashHandler.HashPassword(request.NewPassword);

                resetToken.IsUsed = true;

                await _context.SaveChangesAsync();
            
        }
    }
}
