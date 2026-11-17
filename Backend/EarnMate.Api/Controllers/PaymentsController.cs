using System.Security.Claims;
using Asp.Versioning;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Application.Payments;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EarnMate.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/payments")]
[Authorize(Roles = "Employer")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _payments;
    private readonly IValidator<CreatePaymentForSlotRequest> _createValidator;
    private readonly IValidator<VerifyPaymentRequest> _verifyValidator;

    public PaymentsController(
        IPaymentService payments,
        IValidator<CreatePaymentForSlotRequest> createValidator,
        IValidator<VerifyPaymentRequest> verifyValidator
    )
    {
        _payments = payments;
        _createValidator = createValidator;
        _verifyValidator = verifyValidator;
    }

    [HttpPost]
    public async Task<IActionResult> CreateForSlot(
        CreatePaymentForSlotRequest request,
        CancellationToken cancellationToken
    )
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<PaymentResponse>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        if (!TryGetEmployerUserId(out var employerUserId))
        {
            return Unauthorized(ApiResponse<PaymentResponse>.Fail("Login is required."));
        }

        var result = await _payments.CreateForSlotAsync(
            employerUserId,
            request,
            cancellationToken
        );

        return MapOperationResult(
            result,
            successStatusCode: StatusCodes.Status201Created,
            successMessage: "Payment created",
            includeLocation: true
        );
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken)
    {
        if (!TryGetEmployerUserId(out var employerUserId))
        {
            return Unauthorized(ApiResponse<PaymentResponse>.Fail("Login is required."));
        }

        var payment = await _payments.GetAsync(employerUserId, id, cancellationToken);
        if (payment is null)
        {
            return NotFound(ApiResponse<PaymentResponse>.Fail("Payment was not found."));
        }

        return Ok(ApiResponse<PaymentResponse>.Ok(payment));
    }

    [HttpGet("by-shift/{shiftId:int}")]
    public async Task<IActionResult> ListByShift(int shiftId, CancellationToken cancellationToken)
    {
        if (!TryGetEmployerUserId(out var employerUserId))
        {
            return Unauthorized(
                ApiResponse<IReadOnlyList<PaymentSummary>>.Fail("Login is required.")
            );
        }

        var payments = await _payments.ListByShiftAsync(
            employerUserId,
            shiftId,
            cancellationToken
        );
        return Ok(ApiResponse<IReadOnlyList<PaymentSummary>>.Ok(payments));
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        if (!TryGetEmployerUserId(out var employerUserId))
        {
            return Unauthorized(ApiResponse<PaymentResponse>.Fail("Login is required."));
        }

        var result = await _payments.CancelAsync(employerUserId, id, cancellationToken);
        return MapOperationResult(
            result,
            successStatusCode: StatusCodes.Status200OK,
            successMessage: "Payment cancelled",
            includeLocation: false
        );
    }

    [HttpPost("{id:int}/checkout")]
    public async Task<IActionResult> Checkout(int id, CancellationToken cancellationToken)
    {
        if (!TryGetEmployerUserId(out var employerUserId))
        {
            return Unauthorized(ApiResponse<CheckoutSessionResponse>.Fail("Login is required."));
        }

        if (
            !Request.Headers.TryGetValue("Idempotency-Key", out var idempotencyValues)
            || string.IsNullOrWhiteSpace(idempotencyValues.FirstOrDefault())
        )
        {
            return BadRequest(
                ApiResponse<CheckoutSessionResponse>.Fail("Idempotency-Key header is required.")
            );
        }

        var result = await _payments.StartCheckoutAsync(
            employerUserId,
            id,
            idempotencyValues.ToString(),
            cancellationToken
        );

        return MapCheckoutResult(result);
    }

    [HttpPost("{id:int}/verify")]
    public async Task<IActionResult> Verify(
        int id,
        VerifyPaymentRequest request,
        CancellationToken cancellationToken
    )
    {
        var validation = await _verifyValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(
                ApiResponse<PaymentResponse>.Fail(
                    "Validation failed",
                    validation.Errors.Select(error => error.ErrorMessage)
                )
            );
        }

        if (!TryGetEmployerUserId(out var employerUserId))
        {
            return Unauthorized(ApiResponse<PaymentResponse>.Fail("Login is required."));
        }

        var result = await _payments.VerifyPaymentAsync(
            employerUserId,
            id,
            request,
            cancellationToken
        );

        return MapOperationResult(
            result,
            successStatusCode: StatusCodes.Status200OK,
            successMessage: "Payment verified",
            includeLocation: false
        );
    }

    private bool TryGetEmployerUserId(out int employerUserId) =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out employerUserId);

    private IActionResult MapCheckoutResult(CheckoutOperationResult result)
    {
        if (result.NotFound)
        {
            return NotFound(
                ApiResponse<CheckoutSessionResponse>.Fail(result.Error ?? "Payment was not found.")
            );
        }

        if (result.Conflict)
        {
            return Conflict(
                new ApiResponse<CheckoutSessionResponse>
                {
                    Success = false,
                    Message = result.Error ?? "A checkout conflict occurred.",
                    Data = result.Data,
                    Errors = new List<string>
                    {
                        result.Error ?? "A checkout conflict occurred.",
                    },
                }
            );
        }

        if (!result.Succeeded || result.Data is null)
        {
            return BadRequest(
                ApiResponse<CheckoutSessionResponse>.Fail(
                    result.Error ?? "Checkout could not be started."
                )
            );
        }

        return Ok(ApiResponse<CheckoutSessionResponse>.Ok(result.Data, "Checkout session created"));
    }

    private IActionResult MapOperationResult(
        PaymentOperationResult result,
        int successStatusCode,
        string successMessage,
        bool includeLocation
    )
    {
        if (result.NotFound)
        {
            return NotFound(
                ApiResponse<PaymentResponse>.Fail(result.Error ?? "Payment was not found.")
            );
        }

        if (result.Conflict)
        {
            return Conflict(
                new ApiResponse<PaymentResponse>
                {
                    Success = false,
                    Message = result.Error ?? "A payment conflict occurred.",
                    Data = result.Data,
                    Errors = new List<string>
                    {
                        result.Error ?? "A payment conflict occurred.",
                    },
                }
            );
        }

        if (!result.Succeeded || result.Data is null)
        {
            return BadRequest(
                ApiResponse<PaymentResponse>.Fail(result.Error ?? "Payment request failed.")
            );
        }

        var body = ApiResponse<PaymentResponse>.Ok(result.Data, successMessage);

        if (includeLocation && successStatusCode == StatusCodes.Status201Created)
        {
            return CreatedAtAction(
                nameof(Get),
                new { id = result.Data.Id, version = "1.0" },
                body
            );
        }

        return StatusCode(successStatusCode, body);
    }
}
