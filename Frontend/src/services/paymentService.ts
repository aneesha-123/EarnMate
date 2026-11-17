import { isAxiosError } from 'axios'
import { apiClient } from '../api/client'
import { apiRoutes } from '../api/routs'

type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

/** Mirrors EarnMate.Domain.Entities.Payment.PaymentStatus */
export const PaymentStatus = {
  Pending: 1,
  AwaitingProviderConfirmation: 2,
  Funded: 3,
  PartiallyRefunded: 4,
  Refunded: 5,
  Cancelled: 6,
  Failed: 7,
} as const

export type PaymentStatusCode = (typeof PaymentStatus)[keyof typeof PaymentStatus]

export type CreatePaymentForSlotRequest = {
  shiftId: number
  slotNumber: number
  provider?: string
}

export type PaymentSummary = {
  id: number
  shiftId: number
  slotNumber: number
  amount: number
  currency: string
  provider: string
  status: PaymentStatusCode
  studentUserId: number | null
  applicationId?: number | null
  createdAt: string
  updatedAt: string
  paidAt: string | null
}

/** Funded, paid, unassigned — eligible for hire allocation. */
export function countAvailableFundedSlots(payments: PaymentSummary[]): number {
  return payments.filter(
    (payment) =>
      payment.status === PaymentStatus.Funded &&
      payment.paidAt != null &&
      payment.studentUserId == null &&
      (payment.applicationId == null || payment.applicationId === undefined),
  ).length
}

export function findAllocatedSlotForApplication(
  payments: PaymentSummary[],
  applicationId: number,
): PaymentSummary | undefined {
  return payments.find((payment) => payment.applicationId === applicationId)
}

export type PaymentResponse = {
  id: number
  shiftId: number
  employerUserId: number
  studentUserId: number | null
  applicationId: number | null
  slotNumber: number
  amount: number
  currency: string
  provider: string
  status: PaymentStatusCode
  createdAt: string
  updatedAt: string
  paidAt: string | null
}

export type CheckoutSessionResponse = {
  paymentId: number
  paymentAttemptId: number
  providerOrderId: string
  razorpayKeyId: string
  amount: number
  currency: string
  status: string
}

export type VerifyPaymentRequest = {
  razorpayOrderId: string
  razorpayPaymentId: string
  razorpaySignature: string
}

type RazorpayCheckoutSuccess = {
  razorpay_order_id: string
  razorpay_payment_id: string
  razorpay_signature: string
}

type RazorpayCheckoutOptions = {
  key: string
  amount: number
  currency: string
  order_id: string
  name?: string
  description?: string
  handler: (response: RazorpayCheckoutSuccess) => void
  modal?: {
    ondismiss?: () => void
  }
}

type RazorpayInstance = {
  open: () => void
}

type RazorpayConstructor = new (options: RazorpayCheckoutOptions) => RazorpayInstance

declare global {
  interface Window {
    Razorpay?: RazorpayConstructor
  }
}

const RAZORPAY_SCRIPT_URL = 'https://checkout.razorpay.com/v1/checkout.js'

async function readData<T>(promise: Promise<{ data: ApiResponse<T> }>, fallback: string): Promise<T> {
  const response = await promise
  if (!response.data.success || response.data.data == null) {
    throw new Error(response.data.message || fallback)
  }
  return response.data.data
}

export function createPaymentForSlot(body: CreatePaymentForSlotRequest) {
  return readData(
    apiClient.post<ApiResponse<PaymentResponse>>(apiRoutes.payments.create, body),
    'Payment could not be created.',
  )
}

export function getPayment(id: number) {
  return readData(
    apiClient.get<ApiResponse<PaymentResponse>>(apiRoutes.payments.one(id)),
    'Payment could not be loaded.',
  )
}

export function getPaymentsByShift(shiftId: number) {
  return readData(
    apiClient.get<ApiResponse<PaymentSummary[]>>(apiRoutes.payments.byShift(shiftId)),
    'Payments could not be loaded.',
  )
}

export function cancelPayment(id: number) {
  return readData(
    apiClient.post<ApiResponse<PaymentResponse>>(apiRoutes.payments.cancel(id)),
    'Payment could not be cancelled.',
  )
}

export function startCheckout(paymentId: number, idempotencyKey: string) {
  return readData(
    apiClient.post<ApiResponse<CheckoutSessionResponse>>(
      apiRoutes.payments.checkout(paymentId),
      null,
      {
        headers: {
          'Idempotency-Key': idempotencyKey,
        },
      },
    ),
    'Checkout could not be started.',
  )
}

/** Reuses a stored key for the same payment so repeated Pay clicks stay idempotent. */
export function getOrCreateCheckoutIdempotencyKey(paymentId: number) {
  const storageKey = `earnmate_checkout_idempotency_${paymentId}`
  try {
    const existing = sessionStorage.getItem(storageKey)
    if (existing) return existing
    const created = createCheckoutIdempotencyKey(paymentId)
    sessionStorage.setItem(storageKey, created)
    return created
  } catch {
    return createCheckoutIdempotencyKey(paymentId)
  }
}

export function clearCheckoutIdempotencyKey(paymentId: number) {
  try {
    sessionStorage.removeItem(`earnmate_checkout_idempotency_${paymentId}`)
  } catch {
    // Ignore storage failures.
  }
}

export function verifyPayment(paymentId: number, body: VerifyPaymentRequest) {
  return readData(
    apiClient.post<ApiResponse<PaymentResponse>>(apiRoutes.payments.verify(paymentId), body),
    'Payment could not be verified.',
  )
}

export function createCheckoutIdempotencyKey(paymentId: number) {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return `checkout-${paymentId}-${crypto.randomUUID()}`
  }
  return `checkout-${paymentId}-${Date.now()}-${Math.random().toString(36).slice(2)}`
}

export async function loadRazorpayCheckoutScript(): Promise<RazorpayConstructor> {
  if (typeof window === 'undefined') {
    throw new Error('Razorpay Checkout is only available in the browser.')
  }

  if (window.Razorpay) {
    return window.Razorpay
  }

  await new Promise<void>((resolve, reject) => {
    const existing = document.querySelector<HTMLScriptElement>(
      `script[src="${RAZORPAY_SCRIPT_URL}"]`,
    )
    if (existing) {
      existing.addEventListener('load', () => resolve(), { once: true })
      existing.addEventListener(
        'error',
        () => reject(new Error('Razorpay Checkout script failed to load.')),
        { once: true },
      )
      return
    }

    const script = document.createElement('script')
    script.src = RAZORPAY_SCRIPT_URL
    script.async = true
    script.onload = () => resolve()
    script.onerror = () => reject(new Error('Razorpay Checkout script failed to load.'))
    document.body.appendChild(script)
  })

  if (!window.Razorpay) {
    throw new Error('Razorpay Checkout is unavailable after script load.')
  }

  return window.Razorpay
}

/**
 * Opens Razorpay Checkout using server-returned order/amount/key.
 * Amount is converted to subunits for the Checkout options only; never recalculated from shift data.
 */
export async function openRazorpayCheckout(session: CheckoutSessionResponse): Promise<{
  outcome: 'success' | 'dismissed'
  payment?: RazorpayCheckoutSuccess
}> {
  const Razorpay = await loadRazorpayCheckoutScript()
  const amountSubunits = Math.round(Number(session.amount) * 100)

  return new Promise((resolve) => {
    const checkout = new Razorpay({
      key: session.razorpayKeyId,
      amount: amountSubunits,
      currency: session.currency,
      order_id: session.providerOrderId,
      name: 'EarnMate',
      description: `Payment #${session.paymentId}`,
      handler: (response) => {
        resolve({ outcome: 'success', payment: response })
      },
      modal: {
        ondismiss: () => {
          resolve({ outcome: 'dismissed' })
        },
      },
    })
    checkout.open()
  })
}

export function paymentStatusLabel(status: PaymentStatusCode): string {
  switch (status) {
    case PaymentStatus.Pending:
      return 'Pending'
    case PaymentStatus.AwaitingProviderConfirmation:
      return 'Awaiting Provider Confirmation'
    case PaymentStatus.Funded:
      return 'Funded'
    case PaymentStatus.PartiallyRefunded:
      return 'Partially Refunded'
    case PaymentStatus.Refunded:
      return 'Refunded'
    case PaymentStatus.Cancelled:
      return 'Cancelled'
    case PaymentStatus.Failed:
      return 'Failed'
    default:
      return 'Unknown'
  }
}

export function isPaymentConflictError(error: unknown): boolean {
  return isAxiosError(error) && error.response?.status === 409
}

/** Backend publish gate: Funded + paidAt for every slot 1..studentsNeeded. */
export function findUnfundedRequiredSlots(
  studentsNeeded: number,
  payments: PaymentSummary[],
): number[] {
  const funded = new Set(
    payments
      .filter(
        (payment) =>
          payment.slotNumber >= 1 &&
          payment.slotNumber <= studentsNeeded &&
          payment.status === PaymentStatus.Funded &&
          payment.paidAt != null,
      )
      .map((payment) => payment.slotNumber),
  )
  const unfunded: number[] = []
  for (let slot = 1; slot <= studentsNeeded; slot += 1) {
    if (!funded.has(slot)) unfunded.push(slot)
  }
  return unfunded
}

export function areAllRequiredSlotsFunded(
  studentsNeeded: number,
  payments: PaymentSummary[],
): boolean {
  return studentsNeeded > 0 && findUnfundedRequiredSlots(studentsNeeded, payments).length === 0
}

