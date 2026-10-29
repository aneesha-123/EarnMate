using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Contracts;
using EarnMate.Application.Models.DTO;

namespace EarnMate.Application.Employers
{
    public class EmployerService : IEmployerService
    {
        private readonly IEmployerProfileRepository _employers;

        public EmployerService(IEmployerProfileRepository employer)
        {
            _employers = employer;
        }

        public Task<EmployerProfileResponse> GetMyProfileAsync(
            int userId,
            CancellationToken cancellationToken = default
        )
        {
            return _employers.GetByUserIdAsync(userId, cancellationToken);
        }
    }
}
