using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EarnMate.Application.Contracts;
using EarnMate.Infrastructure.Persistence;
using EarnMate.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace EarnMate.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddDbContext<EarnMateDbContext>(options =>
            options.UseSqlServer(configuration.GetConnectionString("EarnMate")));

            services.AddScoped<IUserRepository, UserRepository>();

            return services;
        }
    }
}
