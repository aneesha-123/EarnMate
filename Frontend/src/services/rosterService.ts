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
  attendanceStatus: 'Not Arrived' | 'Checked In' | 'Checked Out' | string
  hasQr: boolean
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
  checkedInAt: string
  attendanceStatus: string
}

export type CheckInScanResponse = {
  result: CheckInScanResult
  message: string
}

// POST the scanned QR token. Backend hashes it and records check-in when valid.
export async function scanStudentQr(token: string): Promise<CheckInScanResponse> {
  const response = await apiClient.post<ApiResponse<CheckInScanResult>>(apiRoutes.employer.rosterScan, {
    token,
  })

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Check-in failed.')
  }

  return {
    result: response.data.data,
    message: response.data.message || 'Student checked in successfully.',
  }
}
