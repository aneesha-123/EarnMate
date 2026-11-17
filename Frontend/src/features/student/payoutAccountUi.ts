import type {
  PayoutSettlementMethod,
  StudentPaymentAccountResponse,
  StudentPayoutOnboardingRequest,
} from '../../services/payoutService'

/** UI states for /student/payout-account — mapped from backend, not invented DB enums. */
export type PayoutAccountUiState =
  | 'Loading'
  | 'Error'
  | 'NotLinked'
  | 'OnboardingUnavailable'
  | 'Pending'
  | 'Active'
  | 'Rejected'

export function mapPayoutAccountUiState(
  account: StudentPaymentAccountResponse | undefined,
  opts: { isPending: boolean; isError: boolean },
): PayoutAccountUiState {
  if (opts.isPending) return 'Loading'
  if (opts.isError) return 'Error'
  if (!account) return 'NotLinked'

  if (account.accountId == null || !account.accountStatus) {
    return account.onboardingEnabled ? 'NotLinked' : 'OnboardingUnavailable'
  }

  const status = account.accountStatus
  if (status === 'Active' && account.isReadyForPayout) return 'Active'
  if (status === 'Rejected' || status === 'Suspended' || status === 'Failed') return 'Rejected'
  if (
    status === 'Created' ||
    status === 'PendingActivation' ||
    status === 'Inactive' ||
    !account.isReadyForPayout
  ) {
    return 'Pending'
  }

  return 'Pending'
}

export function payoutAccountStatusLabel(state: PayoutAccountUiState): string {
  switch (state) {
    case 'Loading':
      return 'Loading'
    case 'Error':
      return 'Unavailable'
    case 'NotLinked':
    case 'OnboardingUnavailable':
      return 'Not linked'
    case 'Pending':
      return 'Pending'
    case 'Active':
      return 'Active'
    case 'Rejected':
      return 'Failed'
    default:
      return 'Unknown'
  }
}

/* ------------------------------------------------------------------ */
/* Onboarding wizard form helpers (in-memory only; never persisted).   */
/* ------------------------------------------------------------------ */

export type PayoutOnboardingForm = {
  legalName: string
  email: string
  phone: string
  settlementMethod: PayoutSettlementMethod
  bankAccountNumber: string
  bankIfsc: string
  bankBeneficiaryName: string
  upiVpa: string
  upiBeneficiaryName: string
  tncAccepted: boolean
  confirmSubmission: boolean
}

export type PayoutFormErrors = Partial<Record<keyof PayoutOnboardingForm, string>>

export const emptyPayoutOnboardingForm: PayoutOnboardingForm = {
  legalName: '',
  email: '',
  phone: '',
  settlementMethod: 'bank_account',
  bankAccountNumber: '',
  bankIfsc: '',
  bankBeneficiaryName: '',
  upiVpa: '',
  upiBeneficiaryName: '',
  tncAccepted: false,
  confirmSubmission: false,
}

const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const ifscPattern = /^[A-Z]{4}0[A-Z0-9]{6}$/
const upiPattern = /^[A-Za-z0-9._-]{2,}@[A-Za-z][A-Za-z0-9.-]{1,}$/

export function validateAccountInfo(form: PayoutOnboardingForm): PayoutFormErrors {
  const errors: PayoutFormErrors = {}
  if (form.legalName.trim().length < 3) errors.legalName = 'Enter your full legal name.'
  if (!emailPattern.test(form.email.trim())) errors.email = 'Enter a valid email address.'
  const digits = form.phone.replace(/[\s()-]/g, '').replace(/^\+/, '')
  if (!/^\d{10,15}$/.test(digits)) errors.phone = 'Enter a valid phone number (10–15 digits).'
  return errors
}

export function validateSettlement(form: PayoutOnboardingForm): PayoutFormErrors {
  const errors: PayoutFormErrors = {}
  if (form.settlementMethod === 'upi') {
    if (!upiPattern.test(form.upiVpa.trim())) errors.upiVpa = 'Enter a valid UPI ID (name@bank).'
    if (form.upiBeneficiaryName.trim().length < 3) {
      errors.upiBeneficiaryName = 'Enter the beneficiary name.'
    }
    return errors
  }
  if (!/^\d{9,18}$/.test(form.bankAccountNumber.trim())) {
    errors.bankAccountNumber = 'Enter a valid account number (9–18 digits).'
  }
  if (!ifscPattern.test(form.bankIfsc.trim().toUpperCase())) {
    errors.bankIfsc = 'Enter a valid IFSC code (e.g. HDFC0001234).'
  }
  if (form.bankBeneficiaryName.trim().length < 3) {
    errors.bankBeneficiaryName = 'Enter the beneficiary name.'
  }
  return errors
}

export function validateReview(form: PayoutOnboardingForm): PayoutFormErrors {
  const errors: PayoutFormErrors = {}
  if (!form.tncAccepted) errors.tncAccepted = 'You must accept the terms to continue.'
  if (!form.confirmSubmission) errors.confirmSubmission = 'Please confirm your details are correct.'
  return errors
}

export function maskAccountNumber(value: string) {
  const trimmed = value.trim()
  if (trimmed.length <= 4) return trimmed
  return `${'•'.repeat(trimmed.length - 4)}${trimmed.slice(-4)}`
}

export function buildOnboardingRequest(form: PayoutOnboardingForm): StudentPayoutOnboardingRequest {
  const base = {
    legalName: form.legalName.trim(),
    email: form.email.trim(),
    phone: form.phone.trim(),
    settlementMethod: form.settlementMethod,
    tncAccepted: form.tncAccepted,
    confirmSubmission: form.confirmSubmission,
  }
  if (form.settlementMethod === 'upi') {
    return {
      ...base,
      upiVpa: form.upiVpa.trim(),
      upiBeneficiaryName: form.upiBeneficiaryName.trim(),
    }
  }
  return {
    ...base,
    bankAccountNumber: form.bankAccountNumber.trim(),
    bankIfsc: form.bankIfsc.trim().toUpperCase(),
    bankBeneficiaryName: form.bankBeneficiaryName.trim(),
  }
}
