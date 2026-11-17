namespace EarnMate.Application.Contracts;

public enum PaymentSaveOutcome
{
    Succeeded = 1,
    UniqueConstraintViolation = 2,
    ConcurrencyConflict = 3,
    Failed = 4,
}

public sealed class PaymentSaveResult
{
    public PaymentSaveOutcome Outcome { get; init; }

    public Exception? Exception { get; init; }

    public static PaymentSaveResult Succeeded() =>
        new() { Outcome = PaymentSaveOutcome.Succeeded };

    public static PaymentSaveResult UniqueConstraintViolation(Exception exception) =>
        new()
        {
            Outcome = PaymentSaveOutcome.UniqueConstraintViolation,
            Exception = exception,
        };

    public static PaymentSaveResult ConcurrencyConflict(Exception exception) =>
        new()
        {
            Outcome = PaymentSaveOutcome.ConcurrencyConflict,
            Exception = exception,
        };

    public static PaymentSaveResult Failed(Exception exception) =>
        new() { Outcome = PaymentSaveOutcome.Failed, Exception = exception };
}
