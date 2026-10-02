using EarnMate.Application.Contracts;
using EarnMate.Application.Models;
using EarnMate.Domain.Entities.Auth;
using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EarnMate.Application.Auth
{
    public class AuthService :IAuthService
    {
        private readonly IUserRepository _user;
        private readonly PasswordHasher<User> _hasher = new();

        public AuthService(IUserRepository user)
        {
            _user = user;
        }

        public async Task<RegisterResult> RegisterAsync(
            string? email,
            string? phoneE164,
            string password,
            RoleModeEnum roleMode,
            CancellationToken cancellationToken = default
            )
        {
            var normalizedEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
            var normalizedPhone = string.IsNullOrWhiteSpace(phoneE164) ? null : phoneE164.Trim();

            if(normalizedEmail is not null && await _user.GetByEmailAsync(normalizedEmail, cancellationToken) is not null)
            {
                return new RegisterResult { Succeeded = false, Error = "Email is already registered." };
            }

            if (normalizedPhone is not null && await _user.GetByPhoneAsync(normalizedPhone, cancellationToken) is not null)
            {
                return new RegisterResult { Succeeded = false, Error = "Phone is already registered." };
            }

            var role = await _user.GetRolesByModeAsync(roleMode, cancellationToken);
            if(role is null)
            {
                return new RegisterResult { Succeeded = false, Error = "Role was not found." };
            }

            var user = new User
            {
                Email = normalizedEmail,
                PhoneE164 = normalizedPhone,
                RoleId = role.Id,
                IsActive = true,
                Locale = "en",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow

            };

            user.PasswordHash = _hasher.HashPassword(user, password);
            await _user.AddAsync(user, cancellationToken);
            await _user.SaveChangesAsync(cancellationToken);

            return new RegisterResult { Succeeded = true, UserId = user.Id };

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

            if(normalizedEmail is not null)
            {
                user = await _user.GetByEmailAsync(normalizedEmail, cancellationToken);
            }
            else if(normalizedPhone is not null)
            {
                user = await _user.GetByPhoneAsync(normalizedPhone, cancellationToken);
            }

            if(user is null || !user.IsActive)
            {
                return new LoginResult { Succeeded = false, Error = "Invalid email, phone, or password." };
            }

            var verification = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);

            if(verification == PasswordVerificationResult.Failed )
            {
                return new LoginResult { Succeeded = false, Error = "Invalid email, phone, or password." };
            }

            user.LastLoginAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            await _user.SaveChangesAsync(cancellationToken);

            return new LoginResult { Succeeded = true,UserId= user.Id};
        }

    }
}
