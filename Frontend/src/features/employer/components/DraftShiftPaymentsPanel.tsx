import { useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { readApiError } from '../../../services/authService'
import {
  areAllRequiredSlotsFunded,
  cancelPayment,
  clearCheckoutIdempotencyKey,
  createPaymentForSlot,
  getOrCreateCheckoutIdempotencyKey,
  getPaymentsByShift,
  isPaymentConflictError,
  openRazorpayCheckout,
  PaymentStatus,
  paymentStatusLabel,
  startCheckout,
  verifyPayment,
  type PaymentSummary,
} from '../../../services/paymentService'
import { paymentKeys } from '../paymentKeys'

type DraftShiftPaymentsPanelProps = {
  shiftId: number
  studentsNeeded: number
  isDraft: boolean
  onNotice: (text: string, tone: 'success' | 'error') => void
}

type SlotRow = {
  slotNumber: number
  payment?: PaymentSummary
  outsideCapacity: boolean
}

function formatMoney(amount: number, currency: string) {
  const symbol = currency === 'INR' ? '₹' : `${currency} `
  return `${symbol}${amount.toLocaleString('en-IN', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })}`
}

function formatWhen(value: string) {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return value
  return date.toLocaleString('en-IN', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  })
}

function statusTone(status: PaymentSummary['status']) {
  switch (status) {
    case PaymentStatus.Pending:
      return 'bg-amber-50 text-amber-800 border-amber-200'
    case PaymentStatus.Funded:
      return 'bg-emerald-50 text-emerald-800 border-emerald-200'
    case PaymentStatus.PartiallyRefunded:
      return 'bg-amber-50 text-amber-900 border-amber-200'
    case PaymentStatus.Refunded:
      return 'bg-slate-100 text-slate-700 border-slate-200'
    case PaymentStatus.Cancelled:
      return 'bg-slate-100 text-slate-600 border-slate-200'
    case PaymentStatus.Failed:
      return 'bg-rose-50 text-rose-700 border-rose-200'
    case PaymentStatus.AwaitingProviderConfirmation:
      return 'bg-sky-50 text-sky-800 border-sky-200'
    default:
      return 'bg-slate-50 text-slate-700 border-slate-200'
  }
}

function buildSlotRows(
  studentsNeeded: number,
  payments: PaymentSummary[],
): SlotRow[] {
  const paymentsBySlot = new Map<number, PaymentSummary>()
  for (const payment of payments) {
    paymentsBySlot.set(payment.slotNumber, payment)
  }

  const slotNumbers = new Set<number>()
  for (let slot = 1; slot <= studentsNeeded; slot += 1) {
    slotNumbers.add(slot)
  }
  for (const payment of payments) {
    slotNumbers.add(payment.slotNumber)
  }

  return Array.from(slotNumbers)
    .sort((a, b) => a - b)
    .map((slotNumber) => ({
      slotNumber,
      payment: paymentsBySlot.get(slotNumber),
      outsideCapacity: slotNumber > studentsNeeded,
    }))
}

export function DraftShiftPaymentsPanel({
  shiftId,
  studentsNeeded,
  isDraft,
  onNotice,
}: DraftShiftPaymentsPanelProps) {
  const queryClient = useQueryClient()
  const [confirmCancelId, setConfirmCancelId] = useState<number | null>(null)
  const [busySlot, setBusySlot] = useState<number | null>(null)
  const [payingPaymentId, setPayingPaymentId] = useState<number | null>(null)

  const paymentsQuery = useQuery({
    queryKey: paymentKeys.byShift(shiftId),
    queryFn: () => getPaymentsByShift(shiftId),
    enabled: shiftId > 0,
  })

  const rows = useMemo(
    () => buildSlotRows(studentsNeeded, paymentsQuery.data ?? []),
    [studentsNeeded, paymentsQuery.data],
  )

  const historicalOutsideCapacity = rows.filter((row) => row.outsideCapacity && row.payment)
  const allSlotsFunded = areAllRequiredSlotsFunded(studentsNeeded, paymentsQuery.data ?? [])

  const createMutation = useMutation({
    mutationFn: (slotNumber: number) =>
      createPaymentForSlot({
        shiftId,
        slotNumber,
        provider: 'Razorpay',
      }),
    onMutate: (slotNumber) => {
      setBusySlot(slotNumber)
    },
    onSuccess: (payment) => {
      onNotice(
        payment.status === PaymentStatus.Pending
          ? `Slot ${payment.slotNumber} payment record created (Pending — no money collected yet).`
          : `Slot ${payment.slotNumber} payment updated.`,
        'success',
      )
    },
    onError: (error) => {
      if (isPaymentConflictError(error)) {
        onNotice(readApiError(error) || 'A payment already exists for this slot.', 'error')
      } else {
        onNotice(readApiError(error), 'error')
      }
    },
    onSettled: async () => {
      setBusySlot(null)
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(shiftId) })
    },
  })

  const cancelMutation = useMutation({
    mutationFn: (paymentId: number) => cancelPayment(paymentId),
    onMutate: () => {
      setBusySlot(-1)
    },
    onSuccess: (payment) => {
      setConfirmCancelId(null)
      onNotice(`Slot ${payment.slotNumber} payment cancelled.`, 'success')
    },
    onError: (error) => {
      onNotice(readApiError(error), 'error')
    },
    onSettled: async () => {
      setBusySlot(null)
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(shiftId) })
    },
  })

  const payMutation = useMutation({
    mutationFn: async (payment: PaymentSummary) => {
      const session = await startCheckout(
        payment.id,
        getOrCreateCheckoutIdempotencyKey(payment.id),
      )
      const checkout = await openRazorpayCheckout(session)
      if (checkout.outcome === 'dismissed' || !checkout.payment) {
        return { kind: 'dismissed' as const, paymentId: payment.id }
      }

      const verified = await verifyPayment(payment.id, {
        razorpayOrderId: checkout.payment.razorpay_order_id,
        razorpayPaymentId: checkout.payment.razorpay_payment_id,
        razorpaySignature: checkout.payment.razorpay_signature,
      })
      clearCheckoutIdempotencyKey(payment.id)
      return { kind: 'verified' as const, payment: verified }
    },
    onMutate: (payment) => {
      setPayingPaymentId(payment.id)
      setBusySlot(payment.slotNumber)
    },
    onSuccess: (result) => {
      if (result.kind === 'dismissed') {
        onNotice(
          'Checkout closed before confirmation. Refreshing payment status — funding is only confirmed by the server.',
          'error',
        )
        return
      }

      onNotice(
        result.payment.status === PaymentStatus.Funded
          ? `Slot ${result.payment.slotNumber} payment verified and funded.`
          : `Slot ${result.payment.slotNumber} verification completed.`,
        'success',
      )
    },
    onError: (error) => {
      if (isPaymentConflictError(error)) {
        onNotice(
          readApiError(error) ||
            'Checkout is already in progress for this payment. Refresh status and try again if needed.',
          'error',
        )
      } else {
        onNotice(readApiError(error), 'error')
      }
    },
    onSettled: async () => {
      setPayingPaymentId(null)
      setBusySlot(null)
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(shiftId) })
    },
  })

  const mutationPending =
    createMutation.isPending || cancelMutation.isPending || payMutation.isPending

  function renderPaymentDetails(payment: PaymentSummary) {
    return (
      <div className="mt-2 space-y-1 text-sm">
        <p className="font-bold text-slate-800">
          {formatMoney(payment.amount, payment.currency)}
        </p>
        <p className="text-xs font-medium text-slate-500">Provider: {payment.provider}</p>
        <p className="text-xs font-medium text-slate-500">
          Created: {formatWhen(payment.createdAt)}
        </p>
        {payment.updatedAt !== payment.createdAt && (
          <p className="text-xs font-medium text-slate-500">
            Updated: {formatWhen(payment.updatedAt)}
          </p>
        )}
      </div>
    )
  }

  function renderActions(row: SlotRow) {
    const { slotNumber, payment, outsideCapacity } = row
    const slotBusy =
      mutationPending &&
      (busySlot === slotNumber ||
        (busySlot === -1 && confirmCancelId != null && payment?.id === confirmCancelId))
    const payingThis = payment != null && payingPaymentId === payment.id

    if (outsideCapacity) {
      return (
        <p className="text-xs font-semibold text-slate-600">
          Outside current capacity — create/pay is not allowed. Historical record is kept.
          {payment?.status === PaymentStatus.Cancelled
            ? ' Cancelled historical records cannot be reactivated from this view.'
            : ''}
        </p>
      )
    }

    if (!payment) {
      if (!isDraft) return null
      return (
        <button
          type="button"
          disabled={mutationPending}
          onClick={() => createMutation.mutate(slotNumber)}
          className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-xs font-extrabold text-white disabled:cursor-not-allowed disabled:opacity-60"
        >
          {slotBusy ? 'Creating…' : 'Create Payment'}
        </button>
      )
    }

    if (!isDraft) {
      if (
        payment.status === PaymentStatus.Funded ||
        payment.status === PaymentStatus.PartiallyRefunded ||
        payment.status === PaymentStatus.Refunded
      ) {
        return (
          <p className="text-xs font-semibold text-emerald-700">
            {payment.status === PaymentStatus.Funded
              ? 'Funded — payment confirmed by the server.'
              : payment.status === PaymentStatus.PartiallyRefunded
                ? 'Partially refunded.'
                : 'Fully refunded.'}
          </p>
        )
      }
      return (
        <p className="text-xs font-semibold text-slate-600">
          Draft-only create/pay actions are unavailable on a published shift.
        </p>
      )
    }

    if (
      payment.status === PaymentStatus.Pending ||
      payment.status === PaymentStatus.AwaitingProviderConfirmation
    ) {
      if (confirmCancelId === payment.id) {
        return (
          <div className="flex flex-wrap items-center gap-2 rounded-xl border border-rose-200 bg-rose-50 px-3 py-2">
            <p className="text-xs font-semibold text-rose-700">
              Cancel this pending payment record?
            </p>
            <button
              type="button"
              disabled={mutationPending}
              onClick={() => cancelMutation.mutate(payment.id)}
              className="cursor-pointer rounded-lg bg-rose-600 px-3 py-1.5 text-[11px] font-extrabold text-white disabled:opacity-60"
            >
              {slotBusy ? 'Cancelling…' : 'Confirm cancel'}
            </button>
            <button
              type="button"
              disabled={mutationPending}
              onClick={() => setConfirmCancelId(null)}
              className="cursor-pointer rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-[11px] font-bold text-slate-600"
            >
              Keep
            </button>
          </div>
        )
      }

      return (
        <div className="flex flex-wrap items-center gap-2">
          {payment.status === PaymentStatus.Pending && (
            <button
              type="button"
              disabled={mutationPending}
              onClick={() => payMutation.mutate(payment)}
              className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-xs font-extrabold text-white disabled:cursor-not-allowed disabled:opacity-60"
            >
              {payingThis ? 'Opening checkout…' : 'Pay'}
            </button>
          )}
          {payment.status === PaymentStatus.AwaitingProviderConfirmation && (
            <button
              type="button"
              disabled={mutationPending}
              onClick={() => payMutation.mutate(payment)}
              className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-xs font-extrabold text-white disabled:cursor-not-allowed disabled:opacity-60"
            >
              {payingThis ? 'Working…' : 'Continue payment'}
            </button>
          )}
          {payment.status === PaymentStatus.Pending && (
            <button
              type="button"
              disabled={mutationPending}
              onClick={() => setConfirmCancelId(payment.id)}
              className="cursor-pointer rounded-xl border border-slate-300 bg-white px-4 py-2 text-xs font-extrabold text-slate-700 disabled:opacity-60"
            >
              Cancel payment
            </button>
          )}
        </div>
      )
    }

    if (payment.status === PaymentStatus.Cancelled) {
      // PaymentSummary/PaymentResponse do not expose attempt history. Reactivation may fail
      // server-side when attempts exist — do not offer an action that cannot be validated here.
      return (
        <p className="text-xs font-semibold text-slate-600">
          Cancelled — historical record. Reactivation is not offered here because the API does not
          expose whether prior payment attempts exist.
        </p>
      )
    }

    if (payment.status === PaymentStatus.Funded) {
      return (
        <p className="text-xs font-semibold text-emerald-700">
          Funded — cancel, reactivation, and amount changes are not available.
        </p>
      )
    }

    if (payment.status === PaymentStatus.PartiallyRefunded) {
      return <p className="text-xs font-semibold text-amber-800">Partially refunded.</p>
    }

    if (payment.status === PaymentStatus.Refunded) {
      return <p className="text-xs font-semibold text-slate-600">Fully refunded.</p>
    }

    return (
      <p className="text-xs font-semibold text-slate-600">
        No actions available for {paymentStatusLabel(payment.status)} in this phase.
      </p>
    )
  }

  return (
    <section className="rounded-3xl border border-slate-200 bg-white p-5 shadow-sm">
      <h2 className="flex items-center gap-2 text-base font-extrabold">
        <span className="flex h-7 w-7 items-center justify-center rounded-full bg-brand-600 text-xs font-bold text-white">
          5
        </span>
        Slot Payment Records
      </h2>

      {isDraft && paymentsQuery.isSuccess && (
        <div
          className={`mt-3 rounded-2xl border px-4 py-3 text-xs font-semibold ${
            allSlotsFunded
              ? 'border-emerald-200 bg-emerald-50 text-emerald-900'
              : 'border-rose-200 bg-rose-50 text-rose-900'
          }`}
        >
          {allSlotsFunded
            ? 'All required slots are funded. You can publish this draft from the Publish action.'
            : 'Publish is blocked until these slots are funded.'}
        </div>
      )}

      {!isDraft && (
        <p className="mt-2 text-sm font-medium text-slate-600">
          This shift is not a Draft — create/cancel/pay actions are disabled.
        </p>
      )}

      {paymentsQuery.isPending && (
        <p className="mt-4 text-sm font-medium text-slate-500">Loading payment records…</p>
      )}
      {paymentsQuery.isError && (
        <p className="mt-4 text-sm font-semibold text-rose-600">{readApiError(paymentsQuery.error)}</p>
      )}

      {paymentsQuery.isSuccess && rows.length === 0 && (
        <p className="mt-4 rounded-2xl border border-dashed border-slate-200 px-4 py-6 text-center text-sm font-medium text-slate-500">
          No capacity slots and no payment records yet. Set Students Needed and update the shift
          first.
        </p>
      )}

      {paymentsQuery.isSuccess && historicalOutsideCapacity.length > 0 && (
        <p className="mt-3 rounded-2xl border border-slate-200 bg-slate-50 px-4 py-3 text-xs font-semibold text-slate-700">
          {historicalOutsideCapacity.length} payment record
          {historicalOutsideCapacity.length === 1 ? '' : 's'} exist outside current capacity (slot
          {historicalOutsideCapacity.length === 1 ? '' : 's'}{' '}
          {historicalOutsideCapacity.map((row) => row.slotNumber).join(', ')}).
        </p>
      )}

      {paymentsQuery.isSuccess && rows.length > 0 && (
        <ul className="mt-4 space-y-3">
          {rows.map((row) => {
            const { slotNumber, payment, outsideCapacity } = row
            return (
              <li
                key={payment?.id ?? `slot-${slotNumber}`}
                className={`rounded-2xl border px-4 py-4 ${
                  outsideCapacity
                    ? 'border-slate-300 bg-slate-100/90'
                    : 'border-slate-200 bg-slate-50/80'
                }`}
              >
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <div className="flex flex-wrap items-center gap-2">
                      <p className="text-sm font-extrabold text-slate-900">Slot {slotNumber}</p>
                      {outsideCapacity && (
                        <span className="rounded-full border border-slate-400 bg-white px-2 py-0.5 text-[10px] font-bold uppercase tracking-wide text-slate-600">
                          Outside capacity
                        </span>
                      )}
                    </div>
                    {!payment && (
                      <p className="mt-1 text-xs font-medium text-slate-500">
                        No payment record yet for this slot.
                      </p>
                    )}
                    {payment && renderPaymentDetails(payment)}
                  </div>

                  {payment ? (
                    <span
                      className={`rounded-full border px-2.5 py-0.5 text-[11px] font-bold ${statusTone(payment.status)}`}
                    >
                      {paymentStatusLabel(payment.status)}
                    </span>
                  ) : (
                    <span className="rounded-full border border-dashed border-slate-300 px-2.5 py-0.5 text-[11px] font-bold text-slate-500">
                      No record
                    </span>
                  )}
                </div>

                <div className="mt-3 flex flex-wrap items-center gap-2">{renderActions(row)}</div>
              </li>
            )
          })}
        </ul>
      )}
    </section>
  )
}
