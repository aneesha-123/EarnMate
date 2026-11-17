/** Pure helpers for employer roster payout presentation (no optimistic Paid). */

export function formatRosterPayAmount(
  amount: number | null | undefined,
  currency: string | null | undefined,
): string {
  if (amount == null || Number.isNaN(amount)) {
    return '—'
  }
  try {
    return new Intl.NumberFormat('en-IN', {
      style: 'currency',
      currency: currency || 'INR',
      minimumFractionDigits: 2,
    }).format(amount)
  } catch {
    return `${currency || 'INR'} ${amount.toFixed(2)}`
  }
}

export function isPaidTransferStatus(status: string | null | undefined): boolean {
  return status === 'Succeeded'
}

export function createEmployerPayoutIdempotencyKey(paymentId: number): string {
  return `employer-payout-${paymentId}-${crypto.randomUUID()}`
}
