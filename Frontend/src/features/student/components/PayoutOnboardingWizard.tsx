import { useState, type ReactNode } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { readApiError } from '../../../services/authService'
import {
  retryPayoutAccountOnboarding,
  startPayoutAccountOnboarding,
  type StudentPaymentAccountResponse,
} from '../../../services/payoutService'
import {
  buildOnboardingRequest,
  emptyPayoutOnboardingForm,
  mapPayoutAccountUiState,
  maskAccountNumber,
  validateAccountInfo,
  validateReview,
  validateSettlement,
  type PayoutFormErrors,
  type PayoutOnboardingForm,
} from '../payoutAccountUi'

const payoutAccountQueryKey = ['student', 'payment-account'] as const

type Step = 1 | 2 | 3 | 4

const stepTitles: Record<Step, string> = {
  1: 'Account info',
  2: 'Settlement',
  3: 'Review',
  4: 'Result',
}

export type PayoutOnboardingPrefill = {
  legalName?: string | null
  email?: string | null
  phone?: string | null
}

type Props = {
  /** True when the student already has a Failed/Rejected account and should use the retry endpoint. */
  isRetry: boolean
  prefill?: PayoutOnboardingPrefill
  onClose: () => void
}

/**
 * Multi-step Razorpay Route onboarding wizard.
 * Form state (including bank details) lives only in component memory — never in storage.
 */
export function PayoutOnboardingWizard({ isRetry, prefill, onClose }: Props) {
  const queryClient = useQueryClient()
  const [step, setStep] = useState<Step>(1)
  const [edits, setEdits] = useState<Partial<PayoutOnboardingForm>>({})
  const [errors, setErrors] = useState<PayoutFormErrors>({})
  const [submitting, setSubmitting] = useState(false)
  const [submitError, setSubmitError] = useState('')
  const [result, setResult] = useState<StudentPaymentAccountResponse | null>(null)
  const [useRetryEndpoint, setUseRetryEndpoint] = useState(isRetry)

  // Profile values prefill the form; anything the student types overrides them.
  const form: PayoutOnboardingForm = {
    ...emptyPayoutOnboardingForm,
    legalName: prefill?.legalName ?? '',
    email: prefill?.email ?? '',
    phone: prefill?.phone ?? '',
    ...edits,
  }

  function update<K extends keyof PayoutOnboardingForm>(key: K, value: PayoutOnboardingForm[K]) {
    setEdits((current) => ({ ...current, [key]: value }))
    setErrors((current) => ({ ...current, [key]: undefined }))
  }

  function next() {
    const found = step === 1 ? validateAccountInfo(form) : validateSettlement(form)
    setErrors(found)
    if (Object.keys(found).length === 0) setStep((step + 1) as Step)
  }

  async function submit() {
    const found = validateReview(form)
    setErrors(found)
    if (Object.keys(found).length > 0) return

    setSubmitting(true)
    setSubmitError('')
    try {
      const request = buildOnboardingRequest(form)
      const account = useRetryEndpoint
        ? await retryPayoutAccountOnboarding(request)
        : await startPayoutAccountOnboarding(request)
      setResult(account)
      queryClient.setQueryData(payoutAccountQueryKey, account)
      await queryClient.invalidateQueries({ queryKey: payoutAccountQueryKey })
      setStep(4)
    } catch (error) {
      setSubmitError(readApiError(error) || 'Onboarding could not be submitted.')
    } finally {
      setSubmitting(false)
    }
  }

  function retryFromResult() {
    setUseRetryEndpoint(true)
    setResult(null)
    setSubmitError('')
    setEdits((current) => ({ ...current, tncAccepted: false, confirmSubmission: false }))
    setStep(2)
  }

  const resultState = result
    ? mapPayoutAccountUiState(result, { isPending: false, isError: false })
    : null

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 px-4 py-6">
      <div
        role="dialog"
        aria-modal="true"
        aria-label="Link payout account"
        className="max-h-full w-full max-w-lg overflow-y-auto rounded-3xl border border-brand-100 bg-white p-5 shadow-xl"
      >
        <div className="flex items-start justify-between gap-3">
          <div>
            <p className="text-xs font-bold uppercase tracking-wide text-brand-700">
              {useRetryEndpoint ? 'Retry payout setup' : 'Link payout account'}
            </p>
            <h2 className="mt-1 text-lg font-extrabold text-slate-900">{stepTitles[step]}</h2>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="cursor-pointer rounded-lg px-2 py-1 text-sm font-bold text-slate-500 hover:bg-slate-100"
          >
            ✕
          </button>
        </div>

        <ol className="mt-3 flex gap-1.5" aria-label="Progress">
          {([1, 2, 3, 4] as Step[]).map((n) => (
            <li
              key={n}
              aria-current={n === step ? 'step' : undefined}
              className={`h-1.5 flex-1 rounded-full ${n <= step ? 'bg-brand-600' : 'bg-slate-200'}`}
            />
          ))}
        </ol>
        <p className="mt-1 text-[11px] font-semibold text-slate-500">Step {step} of 4</p>

        {step === 1 && (
          <div className="mt-4 space-y-3">
            <Field
              id="payout-legal-name"
              label="Full legal name"
              value={form.legalName}
              error={errors.legalName}
              autoComplete="name"
              onChange={(v) => update('legalName', v)}
            />
            <Field
              id="payout-email"
              label="Email"
              type="email"
              value={form.email}
              error={errors.email}
              autoComplete="email"
              onChange={(v) => update('email', v)}
            />
            <Field
              id="payout-phone"
              label="Phone"
              type="tel"
              value={form.phone}
              error={errors.phone}
              autoComplete="tel"
              onChange={(v) => update('phone', v)}
            />
          </div>
        )}

        {step === 2 && (
          <div className="mt-4 space-y-3">
            {form.settlementMethod === 'bank_account' ? (
              <>
                <p className="rounded-2xl border border-brand-100 bg-brand-50/60 px-3 py-2 text-xs font-semibold text-slate-700">
                  Bank account settlement (works in Razorpay Test Mode). Your details are sent
                  securely to EarnMate and are never stored in your browser.
                </p>
                <Field
                  id="payout-bank-account"
                  label="Bank account number"
                  value={form.bankAccountNumber}
                  error={errors.bankAccountNumber}
                  inputMode="numeric"
                  autoComplete="off"
                  onChange={(v) => update('bankAccountNumber', v.replace(/\s/g, ''))}
                />
                <Field
                  id="payout-bank-ifsc"
                  label="IFSC code"
                  value={form.bankIfsc}
                  error={errors.bankIfsc}
                  autoComplete="off"
                  onChange={(v) => update('bankIfsc', v.toUpperCase())}
                />
                <Field
                  id="payout-bank-beneficiary"
                  label="Beneficiary name"
                  value={form.bankBeneficiaryName}
                  error={errors.bankBeneficiaryName}
                  autoComplete="off"
                  onChange={(v) => update('bankBeneficiaryName', v)}
                />
                <button
                  type="button"
                  onClick={() => update('settlementMethod', 'upi')}
                  className="cursor-pointer text-xs font-bold text-brand-700 underline-offset-2 hover:underline"
                >
                  Advanced: use UPI instead
                </button>
              </>
            ) : (
              <>
                <p className="rounded-2xl border border-amber-200 bg-amber-50 px-3 py-2 text-xs font-semibold text-amber-900">
                  UPI settlement needs Razorpay live keys. It will not work in Test Mode — use bank
                  account for testing.
                </p>
                <Field
                  id="payout-upi-vpa"
                  label="UPI ID"
                  value={form.upiVpa}
                  error={errors.upiVpa}
                  autoComplete="off"
                  onChange={(v) => update('upiVpa', v)}
                />
                <Field
                  id="payout-upi-beneficiary"
                  label="Beneficiary name"
                  value={form.upiBeneficiaryName}
                  error={errors.upiBeneficiaryName}
                  autoComplete="off"
                  onChange={(v) => update('upiBeneficiaryName', v)}
                />
                <button
                  type="button"
                  onClick={() => update('settlementMethod', 'bank_account')}
                  className="cursor-pointer text-xs font-bold text-brand-700 underline-offset-2 hover:underline"
                >
                  Use bank account instead
                </button>
              </>
            )}
          </div>
        )}

        {step === 3 && (
          <div className="mt-4 space-y-3">
            <dl className="grid gap-2 rounded-2xl border border-slate-200 bg-slate-50 p-3 text-sm">
              <ReviewItem label="Legal name" value={form.legalName.trim()} />
              <ReviewItem label="Email" value={form.email.trim()} />
              <ReviewItem label="Phone" value={form.phone.trim()} />
              {form.settlementMethod === 'bank_account' ? (
                <>
                  <ReviewItem label="Settlement" value="Bank account" />
                  <ReviewItem
                    label="Account number"
                    value={maskAccountNumber(form.bankAccountNumber)}
                  />
                  <ReviewItem label="IFSC" value={form.bankIfsc.trim().toUpperCase()} />
                  <ReviewItem label="Beneficiary" value={form.bankBeneficiaryName.trim()} />
                </>
              ) : (
                <>
                  <ReviewItem label="Settlement" value="UPI" />
                  <ReviewItem label="UPI ID" value={form.upiVpa.trim()} />
                  <ReviewItem label="Beneficiary" value={form.upiBeneficiaryName.trim()} />
                </>
              )}
            </dl>

            <Checkbox
              id="payout-tnc"
              checked={form.tncAccepted}
              error={errors.tncAccepted}
              onChange={(v) => update('tncAccepted', v)}
            >
              I accept the payout provider terms and conditions.
            </Checkbox>
            <Checkbox
              id="payout-confirm"
              checked={form.confirmSubmission}
              error={errors.confirmSubmission}
              onChange={(v) => update('confirmSubmission', v)}
            >
              I confirm these details are correct and authorise EarnMate to submit them.
            </Checkbox>

            {submitError && (
              <p role="alert" className="text-xs font-semibold text-rose-700">
                {submitError}
              </p>
            )}
          </div>
        )}

        {step === 4 && result && (
          <div className="mt-4 space-y-3">
            {resultState === 'Active' ? (
              <ResultBox tone="success" title="Payout account active">
                Your payout account is active and ready for payouts.
              </ResultBox>
            ) : resultState === 'Rejected' ? (
              <ResultBox tone="error" title="Account not accepted">
                {result.failureReason || result.message || 'The provider could not verify your details.'}
                {' '}You can correct your details and retry.
              </ResultBox>
            ) : (
              <ResultBox tone="pending" title="Submitted — activation pending">
                Your details were submitted. Your account is not active yet and payouts stay
                unavailable until the provider verifies it. Use “Sync status” on the payout account
                page to check progress.
              </ResultBox>
            )}
            {result.message && resultState !== 'Rejected' && (
              <p className="text-xs font-medium text-slate-500">{result.message}</p>
            )}
          </div>
        )}

        <div className="mt-5 flex justify-between gap-2">
          {step > 1 && step < 4 ? (
            <button
              type="button"
              onClick={() => setStep((step - 1) as Step)}
              disabled={submitting}
              className="cursor-pointer rounded-xl border border-slate-300 px-4 py-2 text-sm font-bold text-slate-700 disabled:opacity-60"
            >
              Back
            </button>
          ) : (
            <span />
          )}
          {step < 3 && (
            <button
              type="button"
              onClick={next}
              className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white"
            >
              Continue
            </button>
          )}
          {step === 3 && (
            <button
              type="button"
              onClick={submit}
              disabled={submitting}
              className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white disabled:opacity-60"
            >
              {submitting ? 'Submitting…' : 'Submit'}
            </button>
          )}
          {step === 4 && (
            <div className="flex gap-2">
              {resultState === 'Rejected' && (
                <button
                  type="button"
                  onClick={retryFromResult}
                  className="cursor-pointer rounded-xl border border-brand-600 px-4 py-2 text-sm font-bold text-brand-700"
                >
                  Retry
                </button>
              )}
              <button
                type="button"
                onClick={onClose}
                className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white"
              >
                Done
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  )
}

function Field({
  id,
  label,
  value,
  error,
  type = 'text',
  inputMode,
  autoComplete,
  onChange,
}: {
  id: string
  label: string
  value: string
  error?: string
  type?: string
  inputMode?: 'numeric' | 'text'
  autoComplete?: string
  onChange: (value: string) => void
}) {
  return (
    <div>
      <label htmlFor={id} className="text-xs font-bold text-slate-700">
        {label}
      </label>
      <input
        id={id}
        type={type}
        value={value}
        inputMode={inputMode}
        autoComplete={autoComplete}
        aria-invalid={error ? true : undefined}
        onChange={(event) => onChange(event.target.value)}
        className={`mt-1 w-full rounded-xl border px-3 py-2 text-sm font-medium text-slate-900 outline-none focus:ring-2 focus:ring-brand-200 ${
          error ? 'border-rose-400' : 'border-slate-300 focus:border-brand-500'
        }`}
      />
      {error && <p className="mt-1 text-xs font-semibold text-rose-600">{error}</p>}
    </div>
  )
}

function Checkbox({
  id,
  checked,
  error,
  onChange,
  children,
}: {
  id: string
  checked: boolean
  error?: string
  onChange: (value: boolean) => void
  children: ReactNode
}) {
  return (
    <div>
      <label htmlFor={id} className="flex cursor-pointer items-start gap-2 text-sm font-medium text-slate-700">
        <input
          id={id}
          type="checkbox"
          checked={checked}
          onChange={(event) => onChange(event.target.checked)}
          className="mt-0.5 h-4 w-4 accent-teal-600"
        />
        <span>{children}</span>
      </label>
      {error && <p className="mt-1 text-xs font-semibold text-rose-600">{error}</p>}
    </div>
  )
}

function ReviewItem({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-3">
      <dt className="text-[11px] font-bold uppercase tracking-wide text-slate-400">{label}</dt>
      <dd className="text-right font-semibold text-slate-800">{value}</dd>
    </div>
  )
}

function ResultBox({
  tone,
  title,
  children,
}: {
  tone: 'success' | 'error' | 'pending'
  title: string
  children: ReactNode
}) {
  const classes =
    tone === 'success'
      ? 'border-emerald-200 bg-emerald-50'
      : tone === 'error'
        ? 'border-rose-200 bg-rose-50'
        : 'border-amber-200 bg-amber-50'
  return (
    <div className={`rounded-2xl border p-4 ${classes}`}>
      <h3 className="text-sm font-extrabold text-slate-900">{title}</h3>
      <p className="mt-1 text-sm font-medium text-slate-700">{children}</p>
    </div>
  )
}
