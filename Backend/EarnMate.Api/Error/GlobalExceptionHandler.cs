using EarnMate.Application.Models;
using Microsoft.AspNetCore.Diagnostics;

namespace EarnMate.Api.Error
{
    public class GlobalExceptionHandler :IExceptionHandler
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
            await httpContext.Response.WriteAsJsonAsync(
                ApiResponse<object>.Fail("an unexpected error occured"),
                cancellationToken

                );

            return true;

        }
    }
}
