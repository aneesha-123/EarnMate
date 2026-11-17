import { apiClient } from '../api/client'
import { apiRoutes } from '../api/routs'

type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export type EmployerRosterStudent = {
  applicationId: number
  studentUserId: number
  fullName: string
  profileImageUrl: string | null
  shiftTitle: string
  shiftDate: string
  checkedInAt: string | null
  checkedOutAt: string | null
  workedMinutes: number | null
  workedHoursLabel: string | null
  attendanceStatus: 'Not Arrived' | 'Checked In' | 'Checked Out' | string
  needsCheckoutCorrection: boolean
  hasQr: boolean
  paymentId: number | null
  payableAmount: number | null
  currency: string
  payoutStatusLabel: string
  payButtonEnabled: boolean
  payDisabledReason: string | null
  transfersFeatureEnabled: boolean
  latestTransferStatus: string | null
  latestSettlementStatus: string | null
  latestTransferId: number | null
}

export type EmployerRosterShift = {
  shiftId: number
  title: string
  startsAt: string
  endsAt: string
  studentsNeeded: number
  students: EmployerRosterStudent[]
}

export type EmployerRosterResult = {
  weekStart: string
  weekEnd: string
  shifts: EmployerRosterShift[]
}

export async function getWeeklyRoster(weekStart?: string): Promise<EmployerRosterResult> {
  const response = await apiClient.get<ApiResponse<EmployerRosterResult>>(apiRoutes.employer.roster, {
    params: weekStart ? { weekStart } : undefined,
  })

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Roster could not be loaded.')
  }

  return response.data.data
}

export type CheckInScanResult = {
  applicationId: number
  studentName: string
  shiftTitle: string
  action: 'CheckIn' | 'CheckOut' | string
  checkedInAt: string | null
  checkedOutAt: string | null
  workedMinutes: number | null
  workedHoursLabel: string | null
  attendanceStatus: string
}

export type CheckInScanResponse = {
  result: CheckInScanResult
  message: string
}

// POST the scanned QR token. Backend hashes it and records check-in or check-out when valid.
export async function scanStudentQr(token: string): Promise<CheckInScanResponse> {
  const response = await apiClient.post<ApiResponse<CheckInScanResult>>(apiRoutes.employer.rosterScan, {
    token,
  })

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Attendance scan failed.')
  }

  return {
    result: response.data.data,
    message: response.data.message || 'Attendance updated successfully.',
  }
}

export type CheckoutCorrectionResult = {
  applicationId: number
  studentName: string
  shiftTitle: string
  checkedInAt: string
  checkedOutAt: string
  workedMinutes: number
  workedHoursLabel: string
  attendanceStatus: string
}

export async function correctCheckout(
  applicationId: number,
  checkedOutAt?: string,
): Promise<{ result: CheckoutCorrectionResult; message: string }> {
  const response = await apiClient.post<ApiResponse<CheckoutCorrectionResult>>(
    apiRoutes.employer.rosterCorrectCheckout(applicationId),
    checkedOutAt ? { checkedOutAt } : {},
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Check-out could not be approved.')
  }

  return {
    result: response.data.data,
    message: response.data.message || 'Missing check-out approved.',
  }
}

export type EmployerTransferResponse = {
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

export async function createEmployerTransfer(
  paymentId: number,
  idempotencyKey: string,
): Promise<{ transfer: EmployerTransferResponse; message: string }> {
  const response = await apiClient.post<ApiResponse<EmployerTransferResponse>>(
    apiRoutes.employer.transfers,
    { paymentId },
    { headers: { 'Idempotency-Key': idempotencyKey } },
  )

  if (!response.data.success || !response.data.data) {
    throw Object.assign(new Error(response.data.message || 'Payout could not be started.'), {
      status: response.status,
      errors: response.data.errors,
    })
  }

  return {
    transfer: response.data.data,
    message: response.data.message || 'Transfer request accepted.',
  }
}
