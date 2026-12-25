using System;

namespace SWWebAPI.Models.Entities
{
    public class PasswordResetToken
    {
        public int Id { get; set; }

        public int SubscriberId { get; set; }

        public string TokenHash { get; set; }

        public DateTime ExpiryDate { get; set; }

        public bool IsUsed { get; set; }

        public DateTime CreatedDate { get; set; }
    }
}
