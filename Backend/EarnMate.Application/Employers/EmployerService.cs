using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Employers
{
    public class EmployerService : IEmployerService
    {
        private readonly IEmployerProfileRepository _employers;
        private readonly IUserRepository _users;

        public EmployerService(IEmployerProfileRepository employer, IUserRepository users)
        {
            _employers = employer;
            _users = users;
        }

        public Task<EmployerProfileResponse?> GetMyProfileAsync(
            int userId,
            CancellationToken cancellationToken = default
        )
        {
            return _employers.GetByUserIdAsync(userId, cancellationToken);
        }

        public async Task<UpdateEmployerProfileResult> UpdateMyProfileAsync(
            int userId,
            UpdateEmployerProfileRequest request,
            CancellationToken cancellationToken = default
        )
        {
            var profile = await _employers.GetByIdAsync(userId, cancellationToken);
            if (profile is null)
            {
                return Failed("Employer profile was not found.");
            }

            if (!await _employers.BusinessCategoryExistsAsync(request.BusinessCategoryId, cancellationToken))
            {
                return Failed("Select a category.");
            }

            if (!await _employers.HubExistsAsync(request.HubId, cancellationToken))
            {
                return Failed("Select a hub.");
            }

            var pan = request.PanNumber.Trim();
            if (await _employers.PanTakenByOtherAsync(pan, userId, cancellationToken))
            {
                return Failed("PAN is already registered.");
            }

            var user = await _users.GetByIdAsync(userId, cancellationToken);
            if (user is null)
            {
                return Failed("Login is required.");
            }

            var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
            var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

            if (email is not null)
            {
                var existing = await _users.GetByEmailAsync(email, cancellationToken);
                if (existing is not null && existing.Id != userId)
                {
                    return Failed("Email is already registered.");
                }
            }

            if (phone is not null)
            {
                var existing = await _users.GetByPhoneAsync(phone, cancellationToken);
                if (existing is not null && existing.Id != userId)
                {
                    return Failed("Phone is already registered.");
                }
            }

            profile.BusinessName = request.BusinessName.Trim();
            profile.OwnerName = request.OwnerName.Trim();
            profile.BusinessCategoryId = request.BusinessCategoryId;
            profile.HubId = request.HubId;
            profile.PanNumber = pan;
            user.Email = email;
            user.PhoneE164 = phone;
            user.UpdatedAt = DateTime.UtcNow;

            await _employers.UpdateAsync(profile, cancellationToken);
            await _users.UpdateAsync(user, cancellationToken);
            await _employers.SaveChangesAsync(cancellationToken);

            return new UpdateEmployerProfileResult
            {
                Succeeded = true,
                Profile = await _employers.GetByUserIdAsync(userId, cancellationToken),
            };
        }

        private static UpdateEmployerProfileResult Failed(string error) =>
            new() { Succeeded = false, Error = error };
    }
}
