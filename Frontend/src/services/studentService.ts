import { apiClient } from '../api/client'
import { apiRoutes } from '../api/routs'
//import { ApiResponse } from './authService'

export type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}//
export type StudentProfile = {
  fullName: string
  email: string | null
  phone: string | null
  collegeId: number
  collegeName: string
  courseId: number
  courseName: string
  semesterId: number
  semesterName: string
}

export type UpdateStudentProfile = {
  fullName: string
  collegeId: number
  courseId: number
  semesterId: number
}

export async function getMyProfile(): Promise<StudentProfile> {
  const response = await apiClient.get<ApiResponse<StudentProfile>>(apiRoutes.students.me)

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Profile could not be loaded.')
  }

  return response.data.data
}

export async function updateMyProfile(profile: UpdateStudentProfile): Promise<StudentProfile> {
  const response = await apiClient.put<ApiResponse<StudentProfile>>(apiRoutes.students.me, profile, {
    headers: { 'Content-Type': 'application/json' },
  })

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Profile could not be updated.')
  }

  return response.data.data
}

export type StudentApplication = {
  id: number
  shiftId: number
  status: string
}

export type StudentApplicationListItem = {
  id: number
  shiftId: number
  roleName: string | null
  businessName: string
  hubName: string
  categoryName: string
  floorStation: string
  startsAt: string
  endsAt: string
  hourlyRateAmount: number
  escrowAmount: number | null
  radiusKm: number
  skillNames: string
  statusName: string
  note: string | null
  appliedAt: string
  offeredAt: string | null
  acceptedAt: string | null
  hiredAt: string | null
}

export type StudentApplicationListResult = {
  totalCount: number
  items: StudentApplicationListItem[]
}

export type StudentApplicationListParams = {
  status?: string
  keyword?: string
  page: number
  pageSize: number
}

export async function applyToShift(shiftId: number): Promise<StudentApplication> {
  const response = await apiClient.post<ApiResponse<StudentApplication>>(apiRoutes.students.applications, { shiftId })

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Application could not be sent.')
  }

  return response.data.data
}

export async function getStudentApplications(
  params: StudentApplicationListParams,
): Promise<StudentApplicationListResult> {
  const response = await apiClient.get<ApiResponse<StudentApplicationListResult>>(
    apiRoutes.students.applications,
    { params },
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Applications could not be loaded.')
  }

  return response.data.data
}

export async function acceptOffer(applicationId: number): Promise<{ id: number; accepted: boolean }> {
  const response = await apiClient.post<ApiResponse<{ id: number; accepted: boolean }>>(
    apiRoutes.students.acceptApplication(applicationId),
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Offer could not be accepted.')
  }

  return response.data.data
}

export type StudentApplicationQr = {
  generated: boolean
  created: boolean
  token: string | null
  studentName: string
  shiftTitle: string
}

// GET the shop-generated QR for a hired application.
export async function getStudentApplicationQr(applicationId: number): Promise<StudentApplicationQr> {
  const response = await apiClient.get<ApiResponse<StudentApplicationQr>>(
    apiRoutes.students.applicationQr(applicationId),
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'QR code could not be loaded.')
  }

  return response.data.data
}