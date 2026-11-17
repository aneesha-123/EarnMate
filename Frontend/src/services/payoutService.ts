import { apiClient } from '../api/client'
import { apiRoutes } from '../api/routs'

type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export type StudentPaymentAccountResponse = {
  accountId: number | null
  provider: string
  accountStatus: string | null
  isCurrent: boolean
  isReadyForPayout: boolean
  onboardingEnabled: boolean
  message: string
  activatedAt: string | null
  maskedProviderAccountId: string | null
  updatedAt: string | null
  providerActivationStatus?: string | null
  failureReason?: string | null
  lastSyncedAt?: string | null
}

export type PayoutSettlementMethod = 'bank_account' | 'upi'

export type StudentPayoutOnboardingRequest = {
  legalName: string
  email: string
  phone: string
  settlementMethod: PayoutSettlementMethod
  bankAccountNumber?: string
  bankIfsc?: string
  bankBeneficiaryName?: string
  upiVpa?: string
  upiBeneficiaryName?: string
  tncAccepted: boolean
  confirmSubmission: boolean
}

export type TransferResponse = {
  transferId: number
  paymentId: number
  attemptNumber: number
  amount: number
  currency: string
  transferStatus: string
  settlementStatus: string
  providerTransferId: string | null
  failureCode: string | null
  failureReason: string | null
  createdAt: string
  updatedAt: string
  initiatedAt: string | null
  settledAt: string | null
}

export type PayoutEligibilityResponse = {
  paymentId: number
  isEligible: boolean
  transfersFeatureEnabled: boolean
  paymentAmount: number
  remainingPayoutAmount: number
  currency: string
  paymentStatus: string
  blockingReasons: string[]
}

async function readData<T>(promise: Promise<{ data: ApiResponse<T> }>, fallback: string): Promise<T> {
  const response = await promise
  if (!response.data.success || response.data.data == null) {
    throw new Error(response.data.message || fallback)
  }
  return response.data.data
}

export function getMyPaymentAccount() {
  return readData(
    apiClient.get<ApiResponse<StudentPaymentAccountResponse>>(apiRoutes.students.paymentAccount),
    'Payment account could not be loaded.',
  )
}

/** Starts server-side Razorpay Route onboarding. Bank details are sent once and never persisted client-side. */
export function startPayoutAccountOnboarding(request: StudentPayoutOnboardingRequest) {
  return readData(
    apiClient.post<ApiResponse<StudentPaymentAccountResponse>>(
      apiRoutes.students.paymentAccountOnboarding,
      request,
    ),
    'Payout account onboarding could not be started.',
  )
}

export function retryPayoutAccountOnboarding(request: StudentPayoutOnboardingRequest) {
  return readData(
    apiClient.post<ApiResponse<StudentPaymentAccountResponse>>(
      apiRoutes.students.paymentAccountOnboardingRetry,
      request,
    ),
    'Payout account onboarding could not be retried.',
  )
}

export function syncPayoutAccountStatus() {
  return readData(
    apiClient.post<ApiResponse<StudentPaymentAccountResponse>>(
      apiRoutes.students.paymentAccountSync,
    ),
    'Payout account status could not be synced.',
  )
}

export function listMyTransfers() {
  return readData(
    apiClient.get<ApiResponse<TransferResponse[]>>(apiRoutes.students.transfers),
    'Transfers could not be loaded.',
  )
}

export function getMyTransfer(transferId: number) {
  return readData(
    apiClient.get<ApiResponse<TransferResponse>>(apiRoutes.students.transfer(transferId)),
    'Transfer could not be loaded.',
  )
}

export function getPayoutEligibility(paymentId: number) {
  return readData(
    apiClient.get<ApiResponse<PayoutEligibilityResponse>>(
      apiRoutes.payments.payoutEligibility(paymentId),
    ),
    'Payout eligibility could not be loaded.',
  )
}

export function formatPayoutMoney(amount: number, currency: string) {
  const symbol = currency === 'INR' ? '₹' : `${currency} `
  return `${symbol}${amount.toLocaleString('en-IN', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })}`
}

export function transferStatusLabel(status: string) {
  switch (status) {
    case 'Created':
    case 'Initiated':
    case 'Processing':
      return 'Pending'
    case 'Succeeded':
      return 'Processed'
    case 'Failed':
    case 'Cancelled':
    case 'Reversed':
      return 'Failed'
    default:
      return status
  }
}
