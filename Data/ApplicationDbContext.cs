using Microsoft.EntityFrameworkCore;
using SWWebAPI.Handler;
using SWWebAPI.Models.Entities;

namespace SWWebAPI.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions options) : base(options)
        {

        }
        public DbSet<Language> language { get; set; }
        public DbSet<Country> country { get; set; }

        public DbSet<ContactEmailDetails> contact_email_details { get; set; }
        public DbSet<employee> employees { get; set; }
        public DbSet<UserAccount> UserAccounts { get; set; }
        public DbSet<menu_list> menu_list { get; set; }
        public DbSet<subscribers> subscribers { get; set; }
        public DbSet<subscriber> subscriber { get; set; }
        //public DbSet<subscription_plan> subscription_plan { get; set; }

        public DbSet<swati_images> swati_images { get; set; }

        public DbSet<MenuSubSectionsDto> MenuSubSections { get; set; }
        public DbSet<PlanPrice> planprice { get; set; }
        public DbSet<SubscriptionPayment> subscription_payment { get; set; }
        public DbSet<Subscription> subscription { get; set; }
        public DbSet<PasswordResetToken> PasswordResetTokens
        {
            get;
            set;
        }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            _ = modelBuilder.Entity<UserAccount>().HasData([
                new UserAccount
                {
                    Id = 1,
                    FullName = "Administrator",
                    UserName = "admin",
                    Password = PasswordHashHandler.HashPassword("admin123"),
                }
                ]);
            modelBuilder.Entity<MenuSubSectionsDto>()
                .HasNoKey()
                .ToView(null);
        }
    }
}
