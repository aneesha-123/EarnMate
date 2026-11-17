using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Employer;
using EarnMate.Domain.Entities.Notification;
using EarnMate.Domain.Entities.Payment;
using EarnMate.Domain.Entities.Shift;
using EarnMate.Domain.Entities.Student;
using Microsoft.EntityFrameworkCore;

namespace EarnMate.Infrastructure.Persistence
{
    public class EarnMateDbContext : DbContext
    {
        public EarnMateDbContext(DbContextOptions<EarnMateDbContext> options)
            : base(options) { }

        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<StudentProfile> studentProfiles => Set<StudentProfile>();
        public DbSet<Colleges> Colleges => Set<Colleges>();
        public DbSet<Courses> Courses => Set<Courses>();
        public DbSet<Semesters> Semesters => Set<Semesters>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
        public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();
        public DbSet<EmployerProfile> EmployerProfiles => Set<EmployerProfile>();
        public DbSet<BusinessCategories> BusinessCategories => Set<BusinessCategories>();
        public DbSet<Hubs> Hubs => Set<Hubs>();
        public DbSet<ShiftRoles> ShiftRoles => Set<ShiftRoles>();
        public DbSet<Skills> Skills => Set<Skills>();
        public DbSet<HourlyRates> HourlyRates => Set<HourlyRates>();
        public DbSet<Shift> Shifts => Set<Shift>();
        public DbSet<ShiftSkill> ShiftSkills => Set<ShiftSkill>();
        public DbSet<ShiftCheckInCode> ShiftCheckInCodes => Set<ShiftCheckInCode>();
        public DbSet<ShiftAttendance> ShiftAttendances => Set<ShiftAttendance>();
        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();
        public DbSet<StudentPaymentAccount> StudentPaymentAccounts => Set<StudentPaymentAccount>();
        public DbSet<Transfer> Transfers => Set<Transfer>();
        public DbSet<Refund> Refunds => Set<Refund>();
        public DbSet<PaymentWebhookEvent> PaymentWebhookEvents => Set<PaymentWebhookEvent>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(EarnMateDbContext).Assembly);
        }
    }
}
