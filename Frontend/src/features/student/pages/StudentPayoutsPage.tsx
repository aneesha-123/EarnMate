import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { readApiError } from '../../../services/authService'
import {
  formatPayoutMoney,
  getMyPaymentAccount,
  listMyTransfers,
  transferStatusLabel,
} from '../../../services/payoutService'

const payoutKeys = {
  account: ['student', 'payment-account'] as const,
  transfers: ['student', 'transfers'] as const,
}

function statusTone(status: string) {
  const label = transferStatusLabel(status)
  if (label === 'Processed') return 'border-emerald-200 bg-emerald-50 text-emerald-800'
  if (label === 'Failed') return 'border-rose-200 bg-rose-50 text-rose-700'
  return 'border-amber-200 bg-amber-50 text-amber-900'
}

export function StudentPayoutsPage() {
  const accountQuery = useQuery({
    queryKey: payoutKeys.account,
    queryFn: getMyPaymentAccount,
  })
  const transfersQuery = useQuery({
    queryKey: payoutKeys.transfers,
    queryFn: listMyTransfers,
  })

  const account = accountQuery.data
  const transfers = transfersQuery.data ?? []

  return (
    <div className="min-h-screen bg-slate-50">
      <AppHeader />
      <main className="mx-auto max-w-3xl px-4 py-8">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <div>
            <h1 className="text-2xl font-extrabold text-slate-900">Payouts</h1>
          </div>
          <div className="flex flex-wrap gap-3">
            <Link
              to="/student/payout-account"
              className="text-sm font-bold text-brand-700 underline-offset-2 hover:underline"
            >
              My Payout Account
            </Link>
            <Link
              to="/student/applications"
              className="text-sm font-bold text-brand-700 underline-offset-2 hover:underline"
            >
              Back to applications
            </Link>
          </div>
        </div>

        <section className="mt-6 rounded-3xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="text-sm font-extrabold text-slate-900">Payment account</h2>
          {accountQuery.isPending && (
            <p className="mt-3 text-sm font-medium text-slate-500">Loading account…</p>
          )}
          {accountQuery.isError && (
            <p className="mt-3 text-sm font-semibold text-rose-600">
              {readApiError(accountQuery.error)}
            </p>
          )}
          {account && (
            <div className="mt-3 space-y-2 text-sm">
              <p className="font-semibold text-slate-800">
                Status:{' '}
                <span className="font-extrabold">
                  {account.isReadyForPayout
                    ? 'Ready'
                    : account.accountStatus ?? 'Not linked'}
                </span>
              </p>
              <p className="text-xs font-medium text-slate-600">{account.message}</p>
              {!account.accountId && (
                <p className="rounded-2xl border border-brand-100 bg-brand-50 px-3 py-2 text-xs font-semibold text-brand-800">
                  Link a payout account to prepare for receiving your earnings.{' '}
                  <Link to="/student/payout-account" className="underline underline-offset-2">
                    Open My Payout Account
                  </Link>
                </p>
              )}
              {!account.onboardingEnabled && (
                <p className="rounded-2xl border border-amber-200 bg-amber-50 px-3 py-2 text-xs font-semibold text-amber-900">
                  Provider account onboarding is disabled. Linked accounts must come from an
                  approved provider registration flow — not from this app.
                </p>
              )}
            </div>
          )}
        </section>

        <section className="mt-5 rounded-3xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="text-sm font-extrabold text-slate-900">Transfer history</h2>
          <p className="mt-1 text-xs font-medium text-slate-500">
            Transfer status and settlement status are shown separately. Pending does not mean
            paid.
          </p>

          {transfersQuery.isPending && (
            <p className="mt-3 text-sm font-medium text-slate-500">Loading transfers…</p>
          )}
          {transfersQuery.isError && (
            <p className="mt-3 text-sm font-semibold text-rose-600">
              {readApiError(transfersQuery.error)}
            </p>
          )}
          {transfersQuery.isSuccess && transfers.length === 0 && (
            <p className="mt-3 text-sm font-medium text-slate-500">
              No transfers yet. After work completion, an employer or admin may initiate a
              payout. Students cannot create transfers here.
            </p>
          )}

          {transfers.length > 0 && (
            <ul className="mt-4 space-y-3">
              {transfers.map((transfer) => (
                <li
                  key={transfer.transferId}
                  className="rounded-2xl border border-slate-200 bg-slate-50/80 px-4 py-3"
                >
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <div>
                      <p className="text-sm font-extrabold text-slate-900">
                        {formatPayoutMoney(transfer.amount, transfer.currency)}
                      </p>
                      <p className="text-[11px] font-medium text-slate-500">
                        Payment #{transfer.paymentId} · Attempt {transfer.attemptNumber}
                      </p>
                    </div>
                    <div className="flex flex-wrap gap-2">
                      <span
                        className={`rounded-full border px-2.5 py-0.5 text-[10px] font-bold ${statusTone(transfer.transferStatus)}`}
                      >
                        Transfer: {transferStatusLabel(transfer.transferStatus)}
                      </span>
                      <span className="rounded-full border border-slate-200 bg-white px-2.5 py-0.5 text-[10px] font-bold text-slate-700">
                        Settlement: {transfer.settlementStatus}
                      </span>
                    </div>
                  </div>
                  {transfer.failureReason && (
                    <p className="mt-2 text-xs font-semibold text-rose-700">
                      {transfer.failureReason}
                    </p>
                  )}
                </li>
              ))}
            </ul>
          )}
        </section>
      </main>
    </div>
  )
}
