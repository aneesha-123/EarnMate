import { useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { readApiError } from '../../../services/authService'
import {
  getMyPaymentAccount,
  syncPayoutAccountStatus,
  type StudentPaymentAccountResponse,
} from '../../../services/payoutService'
import { getMyProfile } from '../../../services/studentService'
import { PayoutOnboardingWizard } from '../components/PayoutOnboardingWizard'
import {
  mapPayoutAccountUiState,
  payoutAccountStatusLabel,
  type PayoutAccountUiState,
} from '../payoutAccountUi'

const accountKey = ['student', 'payment-account'] as const

function formatWhen(value: string | null | undefined) {
  if (!value) return '—'
  return new Date(value).toLocaleString('en-IN', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  })
}

export function StudentPayoutAccountPage() {
  const queryClient = useQueryClient()
  const [modal, setModal] = useState<'none' | 'unavailable' | 'wizard'>('none')
  const [wizardKey, setWizardKey] = useState(0)
  const [syncing, setSyncing] = useState(false)
  const [syncMessage, setSyncMessage] = useState('')
  const [syncError, setSyncError] = useState('')

  const accountQuery = useQuery({
    queryKey: accountKey,
    queryFn: getMyPaymentAccount,
  })

  // Only used to prefill the wizard (name/email/phone). Failure just leaves fields blank.
  const profileQuery = useQuery({
    queryKey: ['student', 'profile'],
    queryFn: getMyProfile,
    enabled: modal === 'wizard',
    retry: false,
  })

  const account = accountQuery.data
  const uiState = mapPayoutAccountUiState(account, {
    isPending: accountQuery.isPending,
    isError: accountQuery.isError,
  })

  function onLinkClick() {
    if (account?.onboardingEnabled) {
      setWizardKey((key) => key + 1)
      setModal('wizard')
      return
    }
    setModal('unavailable')
  }

  async function onSyncClick() {
    setSyncing(true)
    setSyncMessage('')
    setSyncError('')
    try {
      const updated = await syncPayoutAccountStatus()
      queryClient.setQueryData(accountKey, updated)
      await queryClient.invalidateQueries({ queryKey: accountKey })
      setSyncMessage('Status synced with the payout provider.')
    } catch (error) {
      setSyncError(readApiError(error) || 'Status could not be synced.')
    } finally {
      setSyncing(false)
    }
  }

  return (
    <div className="min-h-screen bg-slate-50">
      <AppHeader />
      <main className="mx-auto max-w-3xl px-4 py-8">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <div>
            <p className="text-xs font-bold uppercase tracking-wide text-brand-700">My Payout Account</p>
            <h1 className="mt-1 text-2xl font-extrabold text-slate-900">Receive your earnings securely</h1>
            <p className="mt-1 text-sm font-medium text-slate-600">
              Link your payout account to receive payments for completed shifts.
            </p>
          </div>
          <Link
            to="/student/payouts"
            className="text-sm font-bold text-brand-700 underline-offset-2 hover:underline"
          >
            View payout history
          </Link>
        </div>

        <AccountCard
          uiState={uiState}
          account={account}
          errorMessage={accountQuery.isError ? readApiError(accountQuery.error) : null}
          onLinkClick={onLinkClick}
          onSyncClick={onSyncClick}
          syncing={syncing}
          syncMessage={syncMessage}
          syncError={syncError}
        />

        <section className="mt-5 rounded-3xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="text-sm font-extrabold text-slate-900">Why do I need a payout account?</h2>
          <ol className="mt-3 list-decimal space-y-2 pl-5 text-sm font-medium text-slate-700">
            <li>Complete your shift.</li>
            <li>Employer confirms your work (check-in and check-out).</li>
            <li>Your payout becomes eligible when funding and account rules pass.</li>
            <li>EarnMate initiates the transfer when payout requirements are met.</li>
          </ol>
        </section>
      </main>

      {modal === 'unavailable' && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 px-4">
          <div className="w-full max-w-md rounded-3xl border border-brand-100 bg-white p-5 shadow-xl">
            <h2 className="text-lg font-extrabold text-slate-900">Payout account linking</h2>
            <p className="mt-2 text-sm font-medium text-slate-600">
              Payout account linking is not available yet. Razorpay Route account linking is being
              prepared and is not configured for EarnMate.
            </p>
            <ul className="mt-3 list-disc space-y-1 pl-5 text-xs font-semibold text-slate-600">
              <li>Provider linked-account / Route product approval</li>
              <li>Trusted onboarding that sets ProviderAccountId server-side</li>
              <li>No client-supplied bank or account ids</li>
            </ul>
            <div className="mt-5 flex justify-end">
              <button
                type="button"
                onClick={() => setModal('none')}
                className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white"
              >
                Got it
              </button>
            </div>
          </div>
        </div>
      )}

      {modal === 'wizard' && (
        <PayoutOnboardingWizard
          key={wizardKey}
          isRetry={uiState === 'Rejected'}
          prefill={
            profileQuery.data
              ? {
                  legalName: profileQuery.data.fullName,
                  email: profileQuery.data.email,
                  phone: profileQuery.data.phone,
                }
              : undefined
          }
          onClose={() => setModal('none')}
        />
      )}
    </div>
  )
}

function AccountCard({
  uiState,
  account,
  errorMessage,
  onLinkClick,
  onSyncClick,
  syncing,
  syncMessage,
  syncError,
}: {
  uiState: PayoutAccountUiState
  account: StudentPaymentAccountResponse | undefined
  errorMessage: string | null
  onLinkClick: () => void
  onSyncClick: () => void
  syncing: boolean
  syncMessage: string
  syncError: string
}) {
  if (uiState === 'Loading') {
    return (
      <section className="mt-6 rounded-3xl border border-slate-200 bg-white p-5 shadow-sm">
        <p className="text-sm font-medium text-slate-500">Loading payout account…</p>
      </section>
    )
  }

  if (uiState === 'Error') {
    return (
      <section className="mt-6 rounded-3xl border border-rose-200 bg-white p-5 shadow-sm">
        <h2 className="text-sm font-extrabold text-slate-900">Account unavailable</h2>
        <p className="mt-2 text-sm font-semibold text-rose-600">
          {errorMessage || 'Payout account could not be loaded.'}
        </p>
      </section>
    )
  }

  if (uiState === 'NotLinked' || uiState === 'OnboardingUnavailable') {
    return (
      <section className="mt-6 rounded-3xl border border-slate-200 bg-white p-5 shadow-sm">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 className="text-base font-extrabold text-slate-900">No payout account linked</h2>
            <p className="mt-1 text-sm font-medium text-slate-600">
              You need an active payout account before EarnMate can transfer your earnings.
            </p>
          </div>
          <StatusPill state={uiState} />
        </div>
        <dl className="mt-4 grid gap-2 text-sm sm:grid-cols-3">
          <InfoItem label="Account status" value="Not linked" />
          <InfoItem label="Provider" value={account?.provider || 'Not connected'} />
          <InfoItem label="Transfer availability" value="Not available" />
        </dl>
        {account?.message && (
          <p className="mt-3 text-xs font-medium text-slate-500">{account.message}</p>
        )}
        <button
          type="button"
          onClick={onLinkClick}
          className="mt-4 cursor-pointer rounded-xl bg-brand-600 px-4 py-2.5 text-sm font-bold text-white"
        >
          Link Payout Account
        </button>
      </section>
    )
  }

  if (uiState === 'Active') {
    return (
      <section className="mt-6 rounded-3xl border border-emerald-200 bg-emerald-50/40 p-5 shadow-sm">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 className="text-base font-extrabold text-slate-900">Payout account connected</h2>
            <p className="mt-1 text-sm font-medium text-slate-600">
              Your payout account is active. Transfers still require eligible funded work and
              server-side confirmation.
            </p>
          </div>
          <StatusPill state={uiState} />
        </div>
        <dl className="mt-4 grid gap-2 text-sm sm:grid-cols-2">
          <InfoItem label="Provider" value={account?.provider ?? '—'} />
          <InfoItem label="Account status" value={account?.accountStatus ?? 'Active'} />
          <InfoItem
            label="Account id"
            value={account?.maskedProviderAccountId ?? 'Hidden'}
          />
          <InfoItem label="Activated" value={formatWhen(account?.activatedAt)} />
        </dl>
      </section>
    )
  }

  if (uiState === 'Rejected') {
    return (
      <section className="mt-6 rounded-3xl border border-rose-200 bg-white p-5 shadow-sm">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 className="text-base font-extrabold text-slate-900">Account not accepted</h2>
            <p className="mt-1 text-sm font-medium text-slate-600">
              Your payout account was rejected, failed or suspended. Transfers are not available
              until a valid Active account is linked through the approved provider flow.
            </p>
          </div>
          <StatusPill state={uiState} />
        </div>
        <dl className="mt-4 grid gap-2 text-sm sm:grid-cols-2">
          <InfoItem label="Provider" value={account?.provider ?? '—'} />
          <InfoItem label="Account status" value={account?.accountStatus ?? 'Failed'} />
          <InfoItem label="Last updated" value={formatWhen(account?.updatedAt)} />
        </dl>
        {account?.failureReason && (
          <p className="mt-3 text-xs font-semibold text-rose-700">{account.failureReason}</p>
        )}
        <button
          type="button"
          onClick={onLinkClick}
          className="mt-4 cursor-pointer rounded-xl border border-brand-600 px-4 py-2.5 text-sm font-bold text-brand-700"
        >
          {account?.onboardingEnabled ? 'Retry payout setup' : 'Link Payout Account'}
        </button>
      </section>
    )
  }

  // Pending / inactive / not ready
  return (
    <section className="mt-6 rounded-3xl border border-amber-200 bg-amber-50/50 p-5 shadow-sm">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="text-base font-extrabold text-slate-900">Account activation pending</h2>
          <p className="mt-1 text-sm font-medium text-slate-600">
            Your payout account is not active yet. Transfers will become available after provider
            verification.
          </p>
        </div>
        <StatusPill state={uiState} />
      </div>
      <dl className="mt-4 grid gap-2 text-sm sm:grid-cols-2">
        <InfoItem label="Provider" value={account?.provider ?? '—'} />
        <InfoItem label="Account status" value={account?.accountStatus ?? 'Pending'} />
        <InfoItem label="Activation status" value="Not ready for payout" />
        {account?.providerActivationStatus && (
          <InfoItem label="Provider status" value={account.providerActivationStatus} />
        )}
        <InfoItem label="Last updated" value={formatWhen(account?.updatedAt)} />
        <InfoItem label="Last synced" value={formatWhen(account?.lastSyncedAt)} />
      </dl>
      {account?.message && (
        <p className="mt-3 text-xs font-semibold text-amber-900">{account.message}</p>
      )}
      {syncMessage && <p className="mt-3 text-xs font-semibold text-emerald-700">{syncMessage}</p>}
      {syncError && (
        <p role="alert" className="mt-3 text-xs font-semibold text-rose-700">
          {syncError}
        </p>
      )}
      <button
        type="button"
        onClick={onSyncClick}
        disabled={syncing}
        className="mt-4 cursor-pointer rounded-xl border border-brand-600 px-4 py-2.5 text-sm font-bold text-brand-700 disabled:opacity-60"
      >
        {syncing ? 'Syncing…' : 'Sync status'}
      </button>
    </section>
  )
}

function StatusPill({ state }: { state: PayoutAccountUiState }) {
  const tone =
    state === 'Active'
      ? 'border-emerald-200 bg-emerald-50 text-emerald-800'
      : state === 'Rejected' || state === 'Error'
        ? 'border-rose-200 bg-rose-50 text-rose-700'
        : state === 'Pending'
          ? 'border-amber-200 bg-amber-50 text-amber-900'
          : 'border-slate-200 bg-slate-50 text-slate-700'

  return (
    <span className={`rounded-full border px-2.5 py-1 text-[11px] font-bold ${tone}`}>
      {payoutAccountStatusLabel(state)}
    </span>
  )
}

function InfoItem({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-[11px] font-bold uppercase tracking-wide text-slate-400">{label}</dt>
      <dd className="mt-0.5 font-semibold text-slate-800">{value}</dd>
    </div>
  )
}
