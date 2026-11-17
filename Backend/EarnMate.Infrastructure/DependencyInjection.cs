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
using EarnMate.Application.Options;
using EarnMate.Application.Payments;
using EarnMate.Application.Shifts;
using EarnMate.Application.Students;
using EarnMate.Application.Validation;
using EarnMate.Infrastructure.Auth;
using EarnMate.Infrastructure.Payments;
using EarnMate.Infrastructure.Persistence;
using EarnMate.Infrastructure.Repositories;
using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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
            services.AddScoped<IAppDbTransaction, AppDbTransaction>();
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
            services.AddScoped<IPaymentRepository, PaymentRepository>();
            services.AddScoped<IPaymentAttemptRepository, PaymentAttemptRepository>();
            services.AddScoped<IStudentPaymentAccountRepository, StudentPaymentAccountRepository>();
            services.AddScoped<ITransferRepository, TransferRepository>();
            services.AddScoped<IRefundRepository, RefundRepository>();
            services.AddScoped<IPaymentWebhookEventRepository, PaymentWebhookEventRepository>();
            services
                .AddOptions<RazorpayOptions>()
                .Bind(configuration.GetSection(RazorpayOptions.SectionName))
                .ValidateOnStart();
            services.AddSingleton<IValidateOptions<RazorpayOptions>, RazorpayOptionsValidator>();
            services
                .AddOptions<RazorpayWebhookProcessingOptions>()
                .Bind(configuration.GetSection(RazorpayWebhookProcessingOptions.SectionName))
                .ValidateOnStart();
            services.AddSingleton<
                IValidateOptions<RazorpayWebhookProcessingOptions>,
                RazorpayWebhookProcessingOptionsValidator
            >();
            services
                .AddOptions<TransfersOptions>()
                .Bind(configuration.GetSection(TransfersOptions.SectionName))
                .ValidateOnStart();
            services.AddSingleton<IValidateOptions<TransfersOptions>, TransfersOptionsValidator>();
            services
                .AddOptions<RazorpayRouteOptions>()
                .Bind(configuration.GetSection(RazorpayRouteOptions.SectionName))
                .ValidateOnStart();
            services.AddSingleton<
                IValidateOptions<RazorpayRouteOptions>,
                RazorpayRouteOptionsValidator
            >();
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IRazorpayWebhookWorkerDelay, TaskRazorpayWebhookWorkerDelay>();
            services.AddHostedService<RazorpayWebhookBackgroundService>();
            services.AddScoped<IPaymentProvider, RazorpayPaymentProvider>();
            services
                .AddHttpClient<IRazorpayRouteAccountClient, RazorpayRouteAccountClient>(
                    (sp, client) =>
                    {
                        var route = sp.GetRequiredService<IOptions<RazorpayRouteOptions>>().Value;
                        var baseUrl = string.IsNullOrWhiteSpace(route.BaseUrl)
                            ? "https://api.razorpay.com"
                            : route.BaseUrl.TrimEnd('/');
                        client.BaseAddress = new Uri(baseUrl + "/");
                        client.Timeout = TimeSpan.FromSeconds(
                            route.TimeoutSeconds <= 0 ? 30 : route.TimeoutSeconds
                        );
                    }
                );
            services.AddScoped<IPaymentConfirmationService, PaymentConfirmationService>();
            services.AddScoped<IRazorpayWebhookPayloadParser, RazorpayWebhookPayloadParser>();
            services.AddScoped<IRazorpayWebhookEventHandler, RazorpayWebhookEventHandler>();
            services.AddScoped<IRazorpayWebhookProcessor, RazorpayWebhookProcessor>();
            services.AddScoped<IPaymentService, PaymentService>();
            services.AddScoped<IPayoutFactsReader, PayoutFactsReader>();
            services.AddScoped<IStudentPaymentAccountService, StudentPaymentAccountService>();
            services.AddScoped<ITransferService, TransferService>();
            services.AddScoped<IRazorpayWebhookIngressService, RazorpayWebhookIngressService>();
            services.AddScoped<
                IValidator<CreatePaymentForSlotRequest>,
                CreatePaymentForSlotRequestValidator
            >();
            services.AddScoped<
                IValidator<VerifyPaymentRequest>,
                VerifyPaymentRequestValidator
            >();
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
