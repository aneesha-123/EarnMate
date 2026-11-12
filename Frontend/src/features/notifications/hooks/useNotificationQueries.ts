import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  getNotifications,
  getUnreadNotificationCount,
  markAllNotificationsAsRead,
  markNotificationAsRead,
} from '../../../services/notificationService'
import {
  markAllNotificationsReadInCache,
  markNotificationReadInCache,
} from '../notificationCache'
import { notificationKeys } from '../notificationKeys'

export function useUnreadNotificationCount(options?: { enabled?: boolean }) {
  return useQuery({
    queryKey: notificationKeys.unreadCount,
    queryFn: getUnreadNotificationCount,
    enabled: options?.enabled ?? true,
    // SignalR + reconnect keep this fresh; avoid noisy polling.
    staleTime: 30_000,
  })
}

export function useNotificationList(
  pageNumber: number,
  pageSize: number,
  options?: { enabled?: boolean },
) {
  return useQuery({
    queryKey: notificationKeys.list(pageNumber, pageSize),
    queryFn: () => getNotifications(pageNumber, pageSize),
    enabled: options?.enabled ?? true,
    staleTime: 15_000,
    placeholderData: (previous) => previous,
  })
}

export function useMarkNotificationRead() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: markNotificationAsRead,
    onSuccess: (_data, id) => {
      markNotificationReadInCache(queryClient, id)
    },
    onError: () => {
      // Reconcile from server if optimistic/local patch diverged.
      void queryClient.invalidateQueries({ queryKey: notificationKeys.all })
    },
  })
}

export function useMarkAllNotificationsRead() {
  const queryClient = useQueryClient()

  return useMutation({
    mutationFn: markAllNotificationsAsRead,
    onSuccess: () => {
      markAllNotificationsReadInCache(queryClient)
    },
    onError: () => {
      void queryClient.invalidateQueries({ queryKey: notificationKeys.all })
    },
  })
}
