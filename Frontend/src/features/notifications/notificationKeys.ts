export const notificationKeys = {
  /** Root prefix — remove/invalidate all notification server state for the session. */
  all: ['notifications'] as const,
  unreadCount: ['notifications', 'unread-count'] as const,
  /** Paginated inbox pages share the `notifications` root; page dims avoid colliding with unread-count. */
  list: (pageNumber: number, pageSize: number) =>
    ['notifications', pageNumber, pageSize] as const,
} as const

export function isNotificationListQueryKey(queryKey: readonly unknown[]): boolean {
  return (
    queryKey[0] === 'notifications' &&
    typeof queryKey[1] === 'number' &&
    typeof queryKey[2] === 'number'
  )
}
