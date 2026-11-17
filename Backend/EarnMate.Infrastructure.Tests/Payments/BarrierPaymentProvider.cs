using EarnMate.Application.Contracts;

namespace EarnMate.Infrastructure.Tests.Payments;

/// <summary>
/// Deterministic Razorpay stand-in. Optional barrier forces overlapping FetchPaymentAsync calls.
/// </summary>
public sealed class BarrierPaymentProvider : IPaymentProvider
{
    private readonly Func<string, ProviderPaymentDetails?> _detailsFactory;
    private readonly TaskCompletionSource _releaseFetch =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _enteredFetch =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _fetchCount;
    private readonly int _releaseAfterEntries;

    public BarrierPaymentProvider(
        Func<string, ProviderPaymentDetails?> detailsFactory,
        int releaseAfterEntries = 0
    )
    {
        _detailsFactory = detailsFactory;
        _releaseAfterEntries = releaseAfterEntries;
        if (releaseAfterEntries <= 0)
        {
            _releaseFetch.TrySetResult();
            _enteredFetch.TrySetResult();
        }
    }

    public string ProviderName => "Razorpay";

    public string PublicKeyId => "rzp_test_barrier";

    public int FetchCount => Volatile.Read(ref _fetchCount);

    public Task EnteredFetchTask => _enteredFetch.Task;

    public void ReleaseFetch() => _releaseFetch.TrySetResult();

    public Task<ProviderOrderCreateResult> CreateOrderAsync(
        ProviderOrderCreateRequest request,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            new ProviderOrderCreateResult
            {
                Succeeded = false,
                ErrorMessage = "Not used in concurrency tests.",
            }
        );

    public async Task<ProviderPaymentDetails?> FetchPaymentAsync(
        string providerPaymentId,
        CancellationToken cancellationToken = default
    )
    {
        var count = Interlocked.Increment(ref _fetchCount);
        if (_releaseAfterEntries > 0 && count >= _releaseAfterEntries)
        {
            _enteredFetch.TrySetResult();
        }

        await _releaseFetch.Task.WaitAsync(cancellationToken);
        return _detailsFactory(providerPaymentId);
    }

    public bool VerifyCheckoutSignature(
        string providerOrderId,
        string providerPaymentId,
        string signature,
        int? paymentAttemptId = null
    ) => true;

    public bool VerifyWebhookSignature(string rawBody, string signature) => true;

    public Task<ProviderTransferCreateResult> CreateTransferAsync(
        ProviderTransferCreateRequest request,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            new ProviderTransferCreateResult
            {
                Succeeded = false,
                ErrorCode = "not_used",
                ErrorMessage = "Not used in concurrency tests.",
            }
        );

    public Task<ProviderTransferDetails?> FetchTransferAsync(
        string providerTransferId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<ProviderTransferDetails?>(null);
}
