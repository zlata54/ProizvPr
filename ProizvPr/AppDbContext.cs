using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ProizvPr
{
    public class AppDbContext : DbContext
    {
        public DbSet<User> Users { get; set; }
        public DbSet<Account> Accounts { get; set; }
        public DbSet<UserAccount> UserAccs { get; set; }
        public DbSet<Service> Services { get; set; }
        public DbSet<Debt> Debts { get; set; }
        public DbSet<Meter> Meters { get; set; }
        public DbSet<Reading> Readings { get; set; }
        public DbSet<Payment> Payments { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlServer(
                "Server=localhost\\SQLEXPRESS;Database=payment_system;Trusted_Connection=True;TrustServerCertificate=True;"
            );
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<UserAccount>()
                .HasKey(ua => new { ua.UserId, ua.AccountNumber });

            modelBuilder.Entity<UserAccount>()
                .HasOne(ua => ua.User)
                .WithMany()
                .HasForeignKey(ua => ua.UserId);

            modelBuilder.Entity<UserAccount>()
                .HasOne(ua => ua.Account)
                .WithMany()
                .HasForeignKey(ua => ua.AccountNumber);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Phone)
                .IsUnique();

            modelBuilder.Entity<Account>()
                .HasKey(a => a.AccountNumber);
        }
       
    }

    public class LastReadingResult
    {
        public int meter_id { get; set; }
        public decimal current_value { get; set; }
        public DateTime reading_date { get; set; }
    }

    public class PreviousReadingResult
    {
        public int meter_id { get; set; }
        public decimal previous_value { get; set; }
        public DateTime reading_date { get; set; }
    }


    [Table("users")]
    public class User
    {
        [Key]
        [Column("user_id")]
        public int UserId { get; set; }

        [Column("phone")]
        public string Phone { get; set; }

        [Column("password")]
        public string Password { get; set; }

        [Column("full_name")]
        public string FullName { get; set; }

        [Column("email")]
        public string Email { get; set; }

        [Column("date_of_birth")]
        public DateTime? DateOfBirth { get; set; }

        [Column("role")]
        public string Role { get; set; }

        [Column("who_created")]
        public string WhoCreated { get; set; }

        [Column("when_created")]
        public DateTime WhenCreated { get; set; }
    }

    [Table("accounts")]
    public class Account
    {
        [Key]
        [Column("account_number")]
        public string AccountNumber { get; set; }

        [Column("address")]
        public string Address { get; set; }

        [Column("who_created")]
        public string WhoCreated { get; set; }

        [Column("when_created")]
        public DateTime WhenCreated { get; set; }
    }

    [Table("user_accs")]
    public class UserAccount
    {
        [Column("user_id")]
        public int UserId { get; set; }

        [Column("account_number")]
        public string AccountNumber { get; set; }

        [Column("who_created")]
        public string WhoCreated { get; set; }

        [Column("when_created")]
        public DateTime WhenCreated { get; set; }

        public User User { get; set; }
        public Account Account { get; set; }
    }

    [Table("services")]
    public class Service
    {
        [Key]
        [Column("service_id")]
        public int ServiceId { get; set; }

        [Column("service_name")]
        public string ServiceName { get; set; }

        [Column("is_fixed")]
        public bool IsFixed { get; set; }

        [Column("who_created")]
        public string WhoCreated { get; set; }

        [Column("when_created")]
        public DateTime WhenCreated { get; set; }
    }

    [Table("debts")]
    public class Debt
    {
        [Key]
        [Column("debt_id")]
        public int DebtId { get; set; }

        [Column("account_number")]
        public string AccountNumber { get; set; }

        [Column("service_id")]
        public int ServiceId { get; set; }

        [Column("period_start")]
        public DateTime PeriodStart { get; set; }

        [Column("amount")]
        public decimal Amount { get; set; }

        [Column("who_created")]
        public string WhoCreated { get; set; }

        [Column("when_created")]
        public DateTime WhenCreated { get; set; }
    }

    [Table("meters")]
    public class Meter
    {
        [Key]
        [Column("meter_id")]
        public int MeterId { get; set; }

        [Column("factory_number")]
        public string FactoryNumber { get; set; }

        [Column("account_number")]
        public string AccountNumber { get; set; }

        [Column("service_id")]
        public int ServiceId { get; set; }

        [Column("opening_date")]
        public DateTime OpeningDate { get; set; }

        [Column("last_reading_date")]
        public DateTime? LastReadingDate { get; set; }

        [Column("who_created")]
        public string WhoCreated { get; set; }

        [Column("when_created")]
        public DateTime WhenCreated { get; set; }
    }

    [Table("readings")]
    public class Reading
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        [Column("reading_id")]
        public int ReadingId { get; set; }

        [Column("meter_id")]
        public int MeterId { get; set; }

        [Column("current_value")]
        public decimal CurrentValue { get; set; }

        [Column("reading_date")]
        public DateTime ReadingDate { get; set; }

        [Column("who_created")]
        public int WhoCreated { get; set; }

        [Column("when_created")]
        public DateTime WhenCreated { get; set; }

        public Meter Meter { get; set; }
    }

    [Table("payments")]
    public class Payment
    {
        [Key]
        [Column("payment_id")]
        public int PaymentId { get; set; }

        [Column("account_number")]
        public string AccountNumber { get; set; }

        [Column("service_id")]
        public int ServiceId { get; set; }

        [Column("period_start")]
        public DateTime PeriodStart { get; set; }

        [Column("period_end")]
        public DateTime PeriodEnd { get; set; }

        [Column("payment_date")]
        public DateTime PaymentDate { get; set; }

        [Column("amount")]
        public decimal Amount { get; set; }

        [Column("status")]
        public string Status { get; set; }

        [Column("who_created")]
        public int WhoCreated { get; set; }

        [Column("when_created")]
        public DateTime WhenCreated { get; set; }
    }

    public class DebtBalanceResult
    {
        public int debt_id { get; set; }
        public string account_number { get; set; }
        public int service_id { get; set; }
        public DateTime period_start { get; set; }
        public decimal total_debt { get; set; }
        public decimal paid_amount { get; set; }
        public decimal balance { get; set; }
    }

    public class UnpaidDebtResult
    {
        public int debt_id { get; set; }
        public string account_number { get; set; }
        public int service_id { get; set; }
        public DateTime period_start { get; set; }
        public decimal total_debt { get; set; }
        public decimal paid_amount { get; set; }
        public decimal balance { get; set; }
    }

    public class PaymentFullResult
    {
        public int payment_id { get; set; }
        public string account_number { get; set; }
        public string address { get; set; }
        public string service_name { get; set; }
        public DateTime period_start { get; set; }
        public DateTime period_end { get; set; }
        public DateTime payment_date { get; set; }
        public decimal amount { get; set; }
        public string status { get; set; }
        public int user_id { get; set; }
    }
}