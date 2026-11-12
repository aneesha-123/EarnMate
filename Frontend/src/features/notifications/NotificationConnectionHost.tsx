import { useNotificationConnection } from '../../hooks/useNotificationConnection'
import { useNotificationQuerySync } from './hooks/useNotificationQuerySync'

/** Keeps SignalR + TanStack notification cache in sync for the signed-in user. */
export function NotificationConnectionHost() {
  useNotificationConnection(true)
  useNotificationQuerySync()
  return null
}
