namespace SWWebAPI.Models.Entities
{
    public class PasswordResetEmailRequest
    {
        public string FullName { get; set; }
        public string Email { get; set; }
        public string ResetLink { get; set; }

    }
}
