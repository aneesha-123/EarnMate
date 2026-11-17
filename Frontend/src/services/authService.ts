import { isAxiosError } from 'axios'
import { apiClient } from '../api/client'
import { apiRoutes } from '../api/routs'
export type RoleMode = 1 | 2

export type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export type AuthResponseData = {
  userId: number
  token?: string
  refreshToken?: string
  role?: string
}

export type LookupItem ={
  id:number
  name:string
  number?:number | null
}

//master end points

async function getLookup(url:string) {
  const response = await apiClient.get<ApiResponse<LookupItem[]>>(url)
  return response.data.data ?? []
  
}

export function getColleges()
{
  return getLookup(apiRoutes.colleges)
}

export function getCourses(){
  return getLookup(apiRoutes.courses)
}

export function getSemesters()
{
  return getLookup(apiRoutes.semesters)
}

export function getBusinessCategories()
{
  return getLookup(apiRoutes.businessCategories)
}

export function getHubs()
{
  return getLookup(apiRoutes.hubs)
}

export async function login(email: string, password: string): Promise<AuthResponseData>
 {
  const response = await apiClient.post<ApiResponse<AuthResponseData>>(apiRoutes.auth.login, { email, password })
  
  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Login failed')
  }

  return response.data.data
}

export async function register(
  fullName:string,
  collegeId:number,
  courseId:number,
  semesterId:number,
  businessName:string,
  businessCategoryId:number,
  hubId:number,
  panNumber:string,
  ownerName:string,
  acceptedTerms:boolean,
  email: string,
  phoneE164: string | null,
  password: string,
  roleMode: RoleMode,
): Promise<AuthResponseData>
 {
  const response = await apiClient.post<ApiResponse<AuthResponseData>>(apiRoutes.auth.register, {
    fullName,
    collegeId,
    courseId,
    semesterId,
    businessName,
    businessCategoryId,
    hubId,
    panNumber,
    ownerName,
    acceptedTerms,
    email,
    phoneE164,
    password,
    roleMode,
  })


  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Registration failed')
  }

  return response.data.data
}

export async function logout() {
  const refreshToken = localStorage.getItem('earnmate_refresh_token')
  if (!refreshToken) return

  await apiClient.post(apiRoutes.auth.logout, { refreshToken })
}

export async function forgotPassword(contact: string) {
  const response = await apiClient.post<ApiResponse<object>>(apiRoutes.auth.forgotPassword, {
    contact,
  })
  if (!response.data.success) {
    throw new Error(response.data.message || 'Reset code could not be sent.')
  }
  return response.data.message
}

export async function resendResetCode(contact: string) {
  try {
    const response = await apiClient.post<ApiResponse<object>>(apiRoutes.auth.resendResetCode, {
      contact,
    })
    if (!response.data.success) {
      throw new Error(response.data.message || 'Code could not be resent.')
    }
    return response.data.message
  } catch (error) {
    // Older API builds may not have resend-reset-code yet.
    if (isAxiosError(error) && error.response?.status === 404) {
      return forgotPassword(contact)
    }
    throw error
  }
}

export async function verifyResetCode(contact: string, code: string): Promise<string> {
  const response = await apiClient.post<ApiResponse<{ resetToken: string }>>(
    apiRoutes.auth.verifyResetCode,
    { contact, code },
  )
  if (!response.data.success || !response.data.data?.resetToken) {
    throw new Error(response.data.message || 'Invalid or expired code.')
  }
  return response.data.data.resetToken
}

export async function resetPassword(resetToken: string, password: string, confirmPassword: string) {
  const response = await apiClient.post<ApiResponse<object>>(apiRoutes.auth.resetPassword, {
    resetToken,
    password,
    confirmPassword,
  })
  if (!response.data.success) {
    throw new Error(response.data.message || 'Password could not be reset.')
  }
  return response.data.message
}

export function isApiConflictError(error: unknown) {
  return isAxiosError(error) && error.response?.status === 409
}

/** Phase 3B.6 publish conflict payload (unfundedSlots). */
export function readPublishConflictSlots(error: unknown): number[] {
  if (!isAxiosError(error)) return []
  const data = error.response?.data as
    | { data?: { unfundedSlots?: number[] } }
    | undefined
  const slots = data?.data?.unfundedSlots
  return Array.isArray(slots) ? slots.filter((slot) => Number.isInteger(slot)) : []
}

export function readApiError(error: unknown) {
  if (!isAxiosError(error)) {
    if (error instanceof Error) return error.message
    return 'Request failed.'
  }

  const data = error.response?.data as
    | { message?: string; errors?: string[]; title?: string }
    | string
    | string[]
    | undefined

  if (typeof data === 'string') return data
  if (Array.isArray(data)) return data.join(' ')

  if (data && typeof data === 'object') {
    if (Array.isArray(data.errors) && data.errors.length > 0) {
      return data.errors.join(' ')
    }
    if (data.message) return data.message
    if (data.title) return data.title
  }

  if (error.response?.status === 409) {
    return 'This change conflicts with existing payment records.'
  }

  return 'Request failed.'
}
