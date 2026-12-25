namespace SWWebAPI.Models
{
    public class ForgotPasswordRequest
    {
        public string Email { get; set; }
    }

    public class ResetPasswordRequest
    {
        public string Token { get; set; }

        public string NewPassword { get; set; }

        public string ConfirmPassword { get; set; }
    }

    //public class PasswordResetEmailRequest
    //{
    //    public string FullName { get; set; }

    //    public string Email { get; set; }

    //    public string ResetLink { get; set; }
    //}
}
