using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Auth;
using EarnMate.Application.Candidates;
using EarnMate.Application.Contracts;
using EarnMate.Application.Employers;
using EarnMate.Application.MasterData;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Notifications;
using EarnMate.Application.Shifts;
using EarnMate.Application.Students;
using EarnMate.Application.Validation;
using EarnMate.Infrastructure.Auth;
using EarnMate.Infrastructure.Persistence;
using EarnMate.Infrastructure.Repositories;
using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EarnMate.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration
        )
        {
            services.AddDbContext<EarnMateDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("EarnMate"))
            );
            services.AddDataProtection();
            services.AddSingleton<ICheckInTokenProtector, DataProtectionCheckInTokenProtector>();

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IValidator<RegisterRequest>, RegisterRequestValidator>();
            services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
            services.AddScoped<IMasterDataRepository, MasterDataRepository>();
            services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
            services.AddScoped<IEmployerProfileRepository, EmployerProfileRepository>();
            services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
            services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
            services.AddScoped<IPasswordResetNotifier, SmtpPasswordResetNotifier>();
            services.AddScoped<IStudentService, StudentService>();
            services.AddScoped<IMasterDataService, MasterDataService>();
            services.AddScoped<IEmployerService, EmployerService>();
            services.AddScoped<IShiftRepository, ShiftRepository>();
            services.AddScoped<IShiftService, ShiftService>();
            services.AddScoped<IShiftListRepository, ShiftListRepository>();
            services.AddScoped<IShiftListService, ShiftListService>();
            services.AddScoped<ICandidateListRepository, CandidateListRepository>();
            services.AddScoped<ICandidateListService, CandidateListService>();
            services.AddScoped<IStudentApplicationRepository, StudentApplicationRepository>();
            services.AddScoped<IStudentApplicationService, StudentApplicationService>();
            services.AddScoped<IEmployerRosterRepository, EmployerRosterRepository>();
            services.AddScoped<IEmployerRosterService, EmployerRosterService>();
            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<INotificationDeliveryService, NotificationDeliveryService>();
            services.AddScoped<IValidator<SaveShiftRequest>, SaveShiftRequestValidator>();
            services.AddScoped<IValidator<ForgotPasswordRequest>, ForgotPasswordRequestValidator>();
            services.AddScoped<
                IValidator<ResendResetCodeRequest>,
                ResendResetCodeRequestValidator
            >();
            services.AddScoped<
                IValidator<VerifyResetCodeRequest>,
                VerifyResetCodeRequestValidator
            >();
            services.AddScoped<IValidator<ResetPasswordRequest>, ResetPasswordRequestValidator>();
            services.AddScoped<
                IValidator<UpdateEmployerProfileRequest>,
                UpdateEmployerProfileRequestValidator
            >();
            services.AddScoped<
                IValidator<UpdateStudentProfileRequest>,
                UpdateStudentProfileRequestValidator
            >();
            return services;
        }
    }
}
