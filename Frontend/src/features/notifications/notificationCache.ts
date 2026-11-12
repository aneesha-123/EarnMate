import type { QueryClient } from '@tanstack/react-query'
import type { NotificationRealtimePayload } from '../../services/notificationConnection'
import type {
  NotificationListItem,
  NotificationListResult,
} from '../../services/notificationService'
import { isNotificationListQueryKey, notificationKeys } from './notificationKeys'

export function toNotificationListItem(
  payload: NotificationRealtimePayload,
): NotificationListItem {
  return {
    id: payload.id,
    title: payload.title,
    message: payload.message,
    type: payload.type,
    referenceId: payload.referenceId,
    referenceType: payload.referenceType,
    isRead: payload.isRead,
    readAt: null,
    createdAt: payload.createdAt,
  }
}

export function clearNotificationQueryCache(queryClient: QueryClient) {
  queryClient.removeQueries({ queryKey: notificationKeys.all })
}

/** Refresh persisted inbox + badge after SignalR reconnect (or forced sync). */
export function refreshNotificationQueries(queryClient: QueryClient) {
  void queryClient.invalidateQueries({ queryKey: notificationKeys.all })
}

/**
 * Merge a realtime payload into cached pages without duplicating by id.
 * Page 1 (newest-first) gets a prepend; deeper pages only bump totalCount.
 */
export function applyRealtimeNotification(
  queryClient: QueryClient,
  payload: NotificationRealtimePayload,
) {
  if (!payload || typeof payload.id !== 'number') return

  const incoming = toNotificationListItem(payload)
  const cachedLists = queryClient.getQueriesData<NotificationListResult>({
    queryKey: notificationKeys.all,
  })

  const alreadyPresent = cachedLists.some(
    ([key, data]) =>
      isNotificationListQueryKey(key) && data?.items.some((row) => row.id === incoming.id),
  )

  if (alreadyPresent) {
    return
  }

  for (const [key, data] of cachedLists) {
    if (!isNotificationListQueryKey(key) || !data) continue

    const pageNumber = key[1] as number
    const pageSize = key[2] as number

    if (pageNumber === 1) {
      queryClient.setQueryData<NotificationListResult>(key, {
        totalCount: data.totalCount + 1,
        items: [incoming, ...data.items].slice(0, pageSize),
      })
    } else {
      queryClient.setQueryData<NotificationListResult>(key, {
        ...data,
        totalCount: data.totalCount + 1,
      })
    }
  }

  if (!incoming.isRead) {
    queryClient.setQueryData<number>(notificationKeys.unreadCount, (count) => (count ?? 0) + 1)
  }
}

export function markNotificationReadInCache(queryClient: QueryClient, id: number) {
  let wasUnread = false

  const cachedLists = queryClient.getQueriesData<NotificationListResult>({
    queryKey: notificationKeys.all,
  })

  for (const [key, data] of cachedLists) {
    if (!isNotificationListQueryKey(key) || !data) continue

    let changed = false
    const items = data.items.map((row) => {
      if (row.id !== id || row.isRead) return row
      wasUnread = true
      changed = true
      return {
        ...row,
        isRead: true,
        readAt: new Date().toISOString(),
      }
    })

    if (changed) {
      queryClient.setQueryData<NotificationListResult>(key, { ...data, items })
    }
  }

  if (wasUnread) {
    queryClient.setQueryData<number>(notificationKeys.unreadCount, (count) =>
      Math.max(0, (count ?? 0) - 1),
    )
  }
}

export function markAllNotificationsReadInCache(queryClient: QueryClient) {
  const cachedLists = queryClient.getQueriesData<NotificationListResult>({
    queryKey: notificationKeys.all,
  })

  for (const [key, data] of cachedLists) {
    if (!isNotificationListQueryKey(key) || !data) continue
    queryClient.setQueryData<NotificationListResult>(key, {
      ...data,
      items: data.items.map((row) =>
        row.isRead
          ? row
          : {
              ...row,
              isRead: true,
              readAt: new Date().toISOString(),
            },
      ),
    })
  }

  queryClient.setQueryData<number>(notificationKeys.unreadCount, 0)
}
