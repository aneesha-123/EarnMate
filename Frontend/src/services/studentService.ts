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
  collegeName: string
  courseName: string
  semesterName: string
}

export async function getMyProfile(): Promise<StudentProfile> {
  const response = await apiClient.get<ApiResponse<StudentProfile>>(apiRoutes.students.me)

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Profile could not be loaded.')
  }

  return response.data.data
}

export type StudentApplication = {
  id: number
  shiftId: number
  status: string
}

export async function applyToShift(shiftId: number): Promise<StudentApplication> {
  const response = await apiClient.post<ApiResponse<StudentApplication>>(apiRoutes.students.applications, { shiftId })

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Application could not be sent.')
  }

  return response.data.data
}