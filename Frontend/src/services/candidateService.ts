import { apiClient } from '../api/client'
import { apiRoutes } from '../api/routs'

type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export type CandidateListItem = {
  id: number
  studentUserId: number
  fullName: string
  collegeId: number
  collegeName: string
  courseName: string
  semesterName: string
  roleName: string | null
  startsAt: string
  endsAt: string
  hourlyRateAmount: number
  note: string | null
  skillNames: string
  statusName: string
  appliedAt: string
  shiftId: number
  acceptedAt?: string | null
}

export type CandidateListResult = {
  totalCount: number
  items: CandidateListItem[]
}

export type CandidateDetail = CandidateListItem & {
  floorStation: string
  escrowAmount: number | null
  radiusKm: number
  businessName: string
  hubName: string
}

export type CandidateListParams = {
  status?: string
  keyword?: string
  collegeId?: number
  page: number
  pageSize: number
}

export type CandidateAction = {
  id: number
  status: string
  shiftId?: number
  studentUserId?: number
  applicationId?: number
  paymentId?: number | null
  slotNumber?: number | null
  escrowAmount?: number | null
}

async function readData<T>(promise: Promise<{ data: ApiResponse<T> }>, fallback: string): Promise<T> {
  const response = await promise
  if (!response.data.success || response.data.data == null) {
    throw new Error(response.data.message || fallback)
  }
  return response.data.data
}

export function getCandidates(params: CandidateListParams) {
  return readData(
    apiClient.get<ApiResponse<CandidateListResult>>(apiRoutes.employer.candidates, { params }),
    'Candidates could not be loaded.',
  )
}

export function getCandidate(id: number) {
  return readData(
    apiClient.get<ApiResponse<CandidateDetail>>(apiRoutes.employer.candidate(id)),
    'Candidate could not be loaded.',
  )
}

export function shortlistCandidate(id: number) {
  return readData(
    apiClient.post<ApiResponse<CandidateAction>>(apiRoutes.employer.shortlist(id)),
    'Candidate could not be shortlisted.',
  )
}

export function offerCandidate(id: number, shiftId: number) {
  return readData(
    apiClient.post<ApiResponse<CandidateAction>>(apiRoutes.employer.offer(id), { shiftId }),
    'Shift offer could not be sent.',
  )
}

export function hireCandidate(id: number) {
  return readData(
    apiClient.post<ApiResponse<CandidateAction>>(apiRoutes.employer.hire(id)),
    'Wage could not be placed in escrow.',
  )
}

export type CandidateQr = {
  generated: boolean
  created: boolean
  token: string | null
  studentName: string
  shiftTitle: string
}

// GET the saved QR. generated=false means the hire exists but no code has been created.
export function getCandidateQr(id: number) {
  return readData(
    apiClient.get<ApiResponse<CandidateQr>>(apiRoutes.employer.qr(id)),
    'QR code could not be loaded.',
  )
}

// POST a new QR. A second call returns the same token with created=false.
export function generateCandidateQr(id: number) {
  return readData(
    apiClient.post<ApiResponse<CandidateQr>>(apiRoutes.employer.qr(id)),
    'QR code could not be generated.',
  )
}

// POST a replacement QR. The previous token can no longer be scanned.
export function regenerateCandidateQr(id: number) {
  return readData(
    apiClient.post<ApiResponse<CandidateQr>>(apiRoutes.employer.regenerateQr(id)),
    'QR code could not be regenerated.',
  )
}

export function declineCandidate(id: number) {
  return readData(
    apiClient.post<ApiResponse<CandidateAction>>(apiRoutes.employer.decline(id)),
    'Candidate could not be declined.',
  )
}

export function inviteCandidate(studentUserId: number, shiftId: number) {
  return readData(
    apiClient.post<ApiResponse<CandidateAction>>(apiRoutes.employer.invite, { studentUserId, shiftId }),
    'Invite could not be sent.',
  )
}
