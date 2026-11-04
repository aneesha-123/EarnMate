using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Auth;

namespace EarnMate.Application.Auth
{
    public interface IAuthService
    {
        Task<RegisterResult> RegisterAsync(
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
        );

        Task<LoginResult> LoginAsync(
            string? email,
            string? phoneE164,
            string password,
            CancellationToken cancellationToken = default
        );

        Task<LoginResult> RefreshAsync(
            string plainRefreshToken,
            CancellationToken cancellationToken = default
        );

        Task LogoutAsync(string plainRefreshToken, CancellationToken cancellationToken = default);

        Task<PasswordResetResult> ForgotPasswordAsync(
            string contact,
            CancellationToken cancellationToken = default
        );

        Task<PasswordResetResult> ResendResetCodeAsync(
            string contact,
            CancellationToken cancellationToken = default
        );

        Task<PasswordResetResult> VerifyResetCodeAsync(
            string contact,
            string code,
            CancellationToken cancellationToken = default
        );

        Task<PasswordResetResult> ResetPasswordAsync(
            string resetToken,
            string password,
            CancellationToken cancellationToken = default
        );
    }
}
