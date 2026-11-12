import { apiClient } from '../api/client'
import { apiRoutes } from '../api/routs'

export type ApiResponse<T> = {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

export type NotificationListItem = {
  id: number
  title: string
  message: string
  type: string
  referenceId: number | null
  referenceType: string | null
  isRead: boolean
  readAt: string | null
  createdAt: string
}

export type NotificationListResult = {
  totalCount: number
  items: NotificationListItem[]
}

export async function getNotifications(pageNumber = 1, pageSize = 20): Promise<NotificationListResult> {
  const response = await apiClient.get<ApiResponse<NotificationListResult>>(
    apiRoutes.notifications.list,
    { params: { pageNumber, pageSize } },
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Notifications could not be loaded.')
  }

  return response.data.data
}

export async function getUnreadNotificationCount(): Promise<number> {
  const response = await apiClient.get<ApiResponse<{ unreadCount: number }>>(
    apiRoutes.notifications.unreadCount,
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Unread count could not be loaded.')
  }

  return response.data.data.unreadCount
}

export async function markNotificationAsRead(id: number): Promise<void> {
  const response = await apiClient.patch<ApiResponse<object>>(apiRoutes.notifications.markRead(id))

  if (!response.data.success) {
    throw new Error(response.data.message || 'Notification could not be marked as read.')
  }
}

export async function markAllNotificationsAsRead(): Promise<number> {
  const response = await apiClient.patch<ApiResponse<{ updated: number }>>(
    apiRoutes.notifications.markAllRead,
  )

  if (!response.data.success || !response.data.data) {
    throw new Error(response.data.message || 'Notifications could not be marked as read.')
  }

  return response.data.data.updated
}
