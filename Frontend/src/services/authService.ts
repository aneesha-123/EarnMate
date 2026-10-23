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

export function readApiError(error: unknown) {
  if (!isAxiosError(error)) {
    if (error instanceof Error) return error.message
    return 'Request failed.'
  }

  const data = error.response?.data as ApiResponse<unknown> | string | string[] | undefined

  if (typeof data === 'string') return data
  if (Array.isArray(data)) return data.join(' ')

  if (data && typeof data === 'object') {
    if (Array.isArray(data.errors) && data.errors.length > 0) {
      return data.errors.join(' ')
    }
    if (data.message) return data.message
  }

  return 'Request failed.'
}
