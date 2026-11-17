namespace EarnMate.Infrastructure.Payments;

/// <summary>
/// Abstraction over polling delays so unit tests avoid arbitrary long sleeps.
/// </summary>
public interface IRazorpayWebhookWorkerDelay
{
    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}

public sealed class TaskRazorpayWebhookWorkerDelay : IRazorpayWebhookWorkerDelay
{
    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        Task.Delay(delay, cancellationToken);
}
