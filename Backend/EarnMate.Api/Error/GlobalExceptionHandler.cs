using EarnMate.Application.Models;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EarnMate.Api.Error
{
    public class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken
        )
        {
            _logger.LogError(exception, "Unhandled exception");
            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

            // In Development, surface the real message so schema/DI failures are actionable.
            // Production keeps a generic client message.
            var isDev = string.Equals(
                httpContext.RequestServices
                    .GetService<IHostEnvironment>()
                    ?.EnvironmentName,
                Environments.Development,
                StringComparison.OrdinalIgnoreCase
            );
            var message = isDev
                ? $"{exception.GetType().Name}: {exception.Message}"
                : "an unexpected error occured";

            await httpContext.Response.WriteAsJsonAsync(
                ApiResponse<object>.Fail(message),
                cancellationToken
            );

            return true;
        }
    }
}
