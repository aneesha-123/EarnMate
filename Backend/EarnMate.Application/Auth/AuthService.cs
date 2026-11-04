using System.Security.Cryptography;
using AutoMapper;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Employer;
using EarnMate.Domain.Entities.Student;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace EarnMate.Application.Auth
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _user;
        private readonly IStudentProfileRepository _profiles;
        private readonly IEmployerProfileRepository _employers;
        private readonly IRefreshTokenRepository _refreshTokens;
        private readonly IPasswordResetRepository _passwordResets;
        private readonly IPasswordResetNotifier _passwordResetNotifier;
        private readonly PasswordHasher<User> _hasher = new();
        private readonly ILogger<AuthService> _logger;
        private readonly IMapper _mapper;

        public AuthService(
            IUserRepository user,
            IStudentProfileRepository studentProfile,
            IEmployerProfileRepository employerProfile,
            IRefreshTokenRepository refreshTokens,
            IPasswordResetRepository passwordResets,
            IPasswordResetNotifier passwordResetNotifier,
            ILogger<AuthService> logger,
            IMapper mapper
        )
        {
            _user = user;
            _logger = logger;
            _mapper = mapper;
            _profiles = studentProfile;
            _employers = employerProfile;
            _refreshTokens = refreshTokens;
            _passwordResets = passwordResets;
            _passwordResetNotifier = passwordResetNotifier;
        }

        public async Task<RegisterResult> RegisterAsync(
            string? fullName,
            int? collegeId,
            int? courseId,
            int? semesterId,
            string? businessName,
            int? businessCategoryId,
            int? hubId,
            string? panNumber,
            string? ownerName,
            bool acceptedTerms,
            string? email,
            string? phoneE164,
            string password,
            RoleModeEnum roleMode,
            CancellationToken cancellationToken = default
        )
        {
            var normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
            var normalizedPhone = string.IsNullOrWhiteSpace(phoneE164) ? null : phoneE164.Trim();

            if (
                normalizedEmail is not null
                && await _user.GetByEmailAsync(normalizedEmail, cancellationToken) is not null
            )
            {
                _logger.LogWarning("Registration failed. Email already registered");

                return new RegisterResult
                {
                    Succeeded = false,
                    Error = "Email is already registered.",
                };
            }

            if (
                normalizedPhone is not null
                && await _user.GetByPhoneAsync(normalizedPhone, cancellationToken) is not null
            )
            {
                _logger.LogWarning("Registration failed. Phone already registered");

                return new RegisterResult
                {
                    Succeeded = false,
                    Error = "Phone is already registered.",
                };
            }

            var role = await _user.GetRolesByModeAsync(roleMode, cancellationToken);
            if (role is null)
            {
                _logger.LogInformation("Role Missmatched");

                return new RegisterResult { Succeeded = false, Error = "Role was not found." };
            }

            if (roleMode == RoleModeEnum.Student)
            {
                if (
                    string.IsNullOrWhiteSpace(fullName)
                    || !await _profiles.CollegeExistAsync(collegeId ?? 0, cancellationToken)
                    || !await _profiles.CourseExistAsync(courseId ?? 0, cancellationToken)
                    || !await _profiles.SemesterExistsAsync(semesterId ?? 0, cancellationToken)
                )
                {
                    _logger.LogWarning("Registration failed. Invalid student details.");
                    return new RegisterResult
                    {
                        Succeeded = false,
                        Error = "Student details are incomplete or not found.",
                    };
                }
            }

            var normalizedPan = string.IsNullOrWhiteSpace(panNumber) ? null : panNumber.Trim();

            if (roleMode == RoleModeEnum.Employer)
            {
                if (
                    string.IsNullOrWhiteSpace(businessName)
                    || string.IsNullOrWhiteSpace(ownerName)
                    || normalizedPan is null
                    || !acceptedTerms
                    || !await _employers.BusinessCategoryExistsAsync(
                        businessCategoryId ?? 0,
                        cancellationToken
                    )
                    || !await _employers.HubExistsAsync(hubId ?? 0, cancellationToken)
                )
                {
                    _logger.LogWarning("Registration failed. Invalid employer details.");
                    return new RegisterResult
                    {
                        Succeeded = false,
                        Error = "Employer details are incomplete or not found.",
                    };
                }

                if (await _employers.PanExistsAsync(normalizedPan, cancellationToken))
                {
                    _logger.LogWarning("Registration failed. PAN already registered.");
                    return new RegisterResult
                    {
                        Succeeded = false,
                        Error = "This PAN is already registered.",
                    };
                }
            }

            var user = _mapper.Map<User>(
                new RegisterRequest { Email = normalizedEmail, PhoneE164 = normalizedPhone }
            );

            //    new User
            //{
            //    Email = normalizedEmail,
            //    PhoneE164 = normalizedPhone,
            //    RoleId = role.Id,
            //    IsActive = true,
            //    Locale = "en",
            //    CreatedAt = DateTime.UtcNow,
            //    UpdatedAt = DateTime.UtcNow

            //};

            user.RoleId = role.Id;
            user.PasswordHash = _hasher.HashPassword(user, password);
            await _user.AddAsync(user, cancellationToken);
            await _user.SaveChangesAsync(cancellationToken);

            if (roleMode == RoleModeEnum.Student)
            {
                var profile = _mapper.Map<StudentProfile>(
                    new RegisterRequest
                    {
                        FullName = fullName!,
                        CollegeId = collegeId!.Value,
                        CourseId = courseId!.Value,
                        SemesterId = semesterId!.Value,
                    }
                );
                profile.UserId = user.Id;
                await _profiles.AddAsync(profile, cancellationToken);
                await _profiles.SaveChangesAsync(cancellationToken);
            }

            if (roleMode == RoleModeEnum.Employer)
            {
                var profile = _mapper.Map<EmployerProfile>(
                    new RegisterRequest
                    {
                        BusinessName = businessName!,
                        BusinessCategoryId = businessCategoryId!.Value,
                        HubId = hubId!.Value,
                        PanNumber = normalizedPan!,
                        OwnerName = ownerName!,
                        AcceptedTerms = true,
                    }
                );
                profile.UserId = user.Id;
                await _employers.AddAsync(profile, cancellationToken);
                await _employers.SaveChangesAsync(cancellationToken);
            }

            _logger.LogInformation("User registered. UserId {UserId}", user.Id);

            return Registered(user.Id);
        }

        public async Task<LoginResult> LoginAsync(
            string? email,
            string? phoneE164,
            string password,
            CancellationToken cancellationToken = default
        )
        {
            var normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
            var normalizedPhone = string.IsNullOrWhiteSpace(phoneE164) ? null : phoneE164.Trim();

            User? user = null;

            if (normalizedEmail is not null)
            {
                user = await _user.GetByEmailAsync(normalizedEmail, cancellationToken);
            }
            else if (normalizedPhone is not null)
            {
                user = await _user.GetByPhoneAsync(normalizedPhone, cancellationToken);
            }

            if (user is null || !user.IsActive)
            {
                _logger.LogWarning("Login failed,Invalid email, phone, or password.");

                return new LoginResult
                {
                    Succeeded = false,
                    Error = "Invalid email, phone, or password.",
                };
            }

            //var verification = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);

            //if (verification == PasswordVerificationResult.Failed)
            //{
            //    _logger.LogWarning("Login failed,Password Missmatch");

            //    return new LoginResult
            //    {
            //        Succeeded = false,
            //        Error = "Invalid email, phone, or password.",
            //    };
            //}

            await _refreshTokens.RevokeActiveForUserAsync(user.Id, cancellationToken);

            var plainRefreshToken = RefreshTokenFactory.CreatePlainToken();
            await _refreshTokens.AddAsync(
                new RefreshToken
                {
                    UserId = user.Id,
                    TokenHash = RefreshTokenFactory.Hash(plainRefreshToken),
                    ExpiresAt = DateTime.UtcNow.AddDays(7),
                    CreateAt = DateTime.UtcNow,
                },
                cancellationToken
            );

            user.LastLoginAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            await _user.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Login succeeded. UserId {UserId}", user.Id);

            return LoggedIn(user.Id, user.Role.Mode.ToString(), plainRefreshToken);
        }

        public async Task<LoginResult> RefreshAsync(
            string plainRefreshToken,
            CancellationToken cancellationToken = default
        )
        {
            var existing = await _refreshTokens.GetActiveByHashAsync(
                RefreshTokenFactory.Hash(plainRefreshToken),
                cancellationToken
            );

            if (existing is null || !existing.User.IsActive)
            {
                _logger.LogWarning("Refresh failed");
                return new LoginResult { Succeeded = false, Error = "Invalid refresh token." };
            }

            existing.RevokedAt = DateTime.UtcNow;

            var plainToken = RefreshTokenFactory.CreatePlainToken();
            await _refreshTokens.AddAsync(
                new RefreshToken
                {
                    UserId = existing.UserId,
                    TokenHash = RefreshTokenFactory.Hash(plainToken),
                    ExpiresAt = DateTime.UtcNow.AddDays(7),
                    CreateAt = DateTime.UtcNow,
                },
                cancellationToken
            );

            await _refreshTokens.SaveChangesAsync(cancellationToken);

            return LoggedIn(existing.UserId, existing.User.Role.Mode.ToString(), plainToken);
        }

        public async Task LogoutAsync(
            string plainRefreshToken,
            CancellationToken cancellationToken = default
        )
        {
            if (string.IsNullOrWhiteSpace(plainRefreshToken))
            {
                return;
            }

            var existing = await _refreshTokens.GetActiveByHashAsync(
                RefreshTokenFactory.Hash(plainRefreshToken),
                cancellationToken
            );

            if (existing is null)
            {
                return;
            }

            existing.RevokedAt = DateTime.UtcNow;
            await _refreshTokens.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Logout succeeded. UserId {UserId}", existing.UserId);
        }

        public async Task<PasswordResetResult> ForgotPasswordAsync(
            string contact,
            CancellationToken cancellationToken = default
        )
        {
            var normalized = contact.Trim();
            var user = await FindByContactAsync(normalized, cancellationToken);

            if (user is not null && user.IsActive)
            {
                await IssuePasswordResetCodeAsync(user, normalized, cancellationToken);
                _logger.LogInformation("Password reset requested. UserId {UserId}", user.Id);
            }
            else
            {
                _logger.LogWarning("Password reset requested for unknown or inactive contact.");
            }

            return new PasswordResetResult { Succeeded = true };
        }

        public async Task<PasswordResetResult> ResendResetCodeAsync(
            string contact,
            CancellationToken cancellationToken = default
        )
        {
            var normalized = contact.Trim();
            var user = await FindByContactAsync(normalized, cancellationToken);

            if (user is null || !user.IsActive)
            {
                _logger.LogWarning("Password reset resend requested for unknown or inactive contact.");
                return new PasswordResetResult { Succeeded = true };
            }

            var latest = await _passwordResets.GetLatestForUserAsync(user.Id, cancellationToken);
            if (latest is null)
            {
                return new PasswordResetResult
                {
                    Succeeded = false,
                    Error = "Request a reset code first.",
                };
            }

            // UI enforces the 60s resend timer; backend always issues a fresh code.
            await IssuePasswordResetCodeAsync(user, normalized, cancellationToken);
            _logger.LogInformation("Password reset code resent. UserId {UserId}", user.Id);
            return new PasswordResetResult { Succeeded = true };
        }

        private async Task IssuePasswordResetCodeAsync(
            User user,
            string contact,
            CancellationToken cancellationToken
        )
        {
            await _passwordResets.InvalidateActiveForUserAsync(user.Id, cancellationToken);

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            await _passwordResets.AddAsync(
                new PasswordReset
                {
                    UserId = user.Id,
                    CodeHash = RefreshTokenFactory.Hash(code),
                    ExpiresAt = DateTime.UtcNow.AddMinutes(10),
                    CreateAt = DateTime.UtcNow,
                },
                cancellationToken
            );
            await _passwordResets.SaveChangesAsync(cancellationToken);
            await _passwordResetNotifier.NotifyAsync(contact, code, cancellationToken);
        }

        public async Task<PasswordResetResult> VerifyResetCodeAsync(
            string contact,
            string code,
            CancellationToken cancellationToken = default
        )
        {
            var user = await FindByContactAsync(contact.Trim(), cancellationToken);
            if (user is null || !user.IsActive)
            {
                return new PasswordResetResult
                {
                    Succeeded = false,
                    Error = "Invalid or expired code.",
                };
            }

            var reset = await _passwordResets.GetLatestActiveForUserAsync(
                user.Id,
                cancellationToken
            );
            if (reset is null)
            {
                return new PasswordResetResult
                {
                    Succeeded = false,
                    Error = "Invalid or expired code.",
                };
            }

            if (reset.AttemptCount >= 5)
            {
                reset.UsedAt = DateTime.UtcNow;
                await _passwordResets.SaveChangesAsync(cancellationToken);
                return new PasswordResetResult
                {
                    Succeeded = false,
                    Error = "Too many attempts. Request a new code.",
                };
            }

            reset.AttemptCount += 1;
            if (
                !string.Equals(
                    reset.CodeHash,
                    RefreshTokenFactory.Hash(code.Trim()),
                    StringComparison.Ordinal
                )
            )
            {
                await _passwordResets.SaveChangesAsync(cancellationToken);
                return new PasswordResetResult
                {
                    Succeeded = false,
                    Error = "Invalid or expired code.",
                };
            }

            var plainToken = RefreshTokenFactory.CreatePlainToken();
            reset.CodeVerified = true;
            reset.ResetTokenHash = RefreshTokenFactory.Hash(plainToken);
            reset.ExpiresAt = DateTime.UtcNow.AddMinutes(15);
            await _passwordResets.SaveChangesAsync(cancellationToken);

            return new PasswordResetResult { Succeeded = true, ResetToken = plainToken };
        }

        public async Task<PasswordResetResult> ResetPasswordAsync(
            string resetToken,
            string password,
            CancellationToken cancellationToken = default
        )
        {
            var reset = await _passwordResets.GetByResetTokenHashAsync(
                RefreshTokenFactory.Hash(resetToken),
                cancellationToken
            );
            if (reset is null)
            {
                return new PasswordResetResult
                {
                    Succeeded = false,
                    Error = "Invalid or expired reset token.",
                };
            }

            var user = await _user.GetByIdAsync(reset.UserId, cancellationToken);
            if (user is null || !user.IsActive)
            {
                return new PasswordResetResult
                {
                    Succeeded = false,
                    Error = "Invalid or expired reset token.",
                };
            }

            user.PasswordHash = _hasher.HashPassword(user, password);
            user.UpdatedAt = DateTime.UtcNow;
            reset.UsedAt = DateTime.UtcNow;

            await _passwordResets.SaveChangesAsync(cancellationToken);
            await _refreshTokens.RevokeActiveForUserAsync(user.Id, cancellationToken);
            await _refreshTokens.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Password reset completed. UserId {UserId}", user.Id);
            return new PasswordResetResult { Succeeded = true };
        }

        private async Task<User?> FindByContactAsync(
            string contact,
            CancellationToken cancellationToken
        )
        {
            if (contact.Contains('@'))
            {
                return await _user.GetByEmailAsync(contact, cancellationToken);
            }

            return await _user.GetByPhoneAsync(contact, cancellationToken);
        }

        private RegisterResult Registered(int userId)
        {
            var result = new RegisterResult { Succeeded = true, UserId = userId };
            return new RegisterResult
            {
                Succeeded = true,
                UserId = userId,
                Data = _mapper.Map<AuthResponseData>(result),
            };
        }

        private LoginResult LoggedIn(int userId, string role, string refreshToken)
        {
            var result = new LoginResult
            {
                Succeeded = true,
                UserId = userId,
                Role = role,
                RefreshToken = refreshToken,
            };
            return new LoginResult
            {
                Succeeded = true,
                UserId = userId,
                Role = role,
                RefreshToken = refreshToken,
                Data = _mapper.Map<AuthResponseData>(result),
            };
        }
    }
}
