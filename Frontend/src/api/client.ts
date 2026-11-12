import axios, { isAxiosError } from 'axios'
import { apiRoutes } from './routs'
import { stopNotificationConnection } from '../services/notificationConnection'

const apiUrl = import.meta.env.VITE_API_BASE_URL

export const apiClient = axios.create({
  baseURL: apiUrl,
})

declare module 'axios' {
  export interface InternalAxiosRequestConfig {
    _retry?: boolean
  }
}

apiClient.interceptors.request.use((config) => {
  const token = localStorage.getItem('earnmate_token')
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

let refreshPromise: Promise<string> | null = null

apiClient.interceptors.response.use(
  (response) => response,
  async (error) => {
    const original = error.config
    const url = original?.url ?? ''
    const isAuthCall =
      url.includes(apiRoutes.auth.login) ||
      url.includes(apiRoutes.auth.refresh) ||
      url.includes(apiRoutes.auth.logout)

    if (!isAxiosError(error) || error.response?.status !== 401 || original?._retry || isAuthCall) {
      return Promise.reject(error)
    }

    const storedRefresh = localStorage.getItem('earnmate_refresh_token')
    if (!storedRefresh) return Promise.reject(error)

    original._retry = true

    try {
      if (!refreshPromise) {
        refreshPromise = apiClient
          .post(apiRoutes.auth.refresh, { refreshToken: storedRefresh })
          .then((response) => {
            const data = response.data?.data
            if (data?.token) localStorage.setItem('earnmate_token', data.token)
            if (data?.refreshToken) localStorage.setItem('earnmate_refresh_token', data.refreshToken)
            return data?.token as string
          })
          .finally(() => {
            refreshPromise = null
          })
      }

      const newToken = await refreshPromise
      original.headers.Authorization = `Bearer ${newToken}`
      return apiClient(original)
    } catch (refreshError) {
      localStorage.removeItem('earnmate_token')
      localStorage.removeItem('earnmate_refresh_token')
      void stopNotificationConnection({ force: true })
      window.dispatchEvent(new Event('earnmate:session-ended'))
      return Promise.reject(refreshError)
    }
  },
)
