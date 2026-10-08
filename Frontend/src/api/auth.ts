import { isAxiosError } from 'axios'
import { apiClient } from './client'

export type RoleMode = 1 | 2

export type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export type AuthResponseData = {
  userId: number
}

export async function login(email: string, password: string) {
  const response = await apiClient.post<ApiResponse<AuthResponseData>>(
    '/api/v1/auth/login',
    {
      email,
      password,
    },
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Login failed')
  }

  return response.data.data
}

export async function register(
  email: string,
  phoneE164: string | null,
  password: string,
  roleMode: RoleMode,
) {
  const response = await apiClient.post<ApiResponse<AuthResponseData>>(
    '/api/v1/auth/register',
    {
      email,
      phoneE164,
      password,
      roleMode,
    },
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Registration failed')
  }

  return response.data.data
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
