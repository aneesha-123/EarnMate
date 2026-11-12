import { useEffect } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import {
  subscribeNotificationConnectionState,
  subscribeReceiveNotification,
} from '../../../services/notificationConnection'
import {
  applyRealtimeNotification,
  clearNotificationQueryCache,
  refreshNotificationQueries,
} from '../notificationCache'

/**
 * Bridges SignalR → TanStack Query for the authenticated session.
 * Mount once under RequireAuth (via NotificationConnectionHost).
 */
export function useNotificationQuerySync() {
  const queryClient = useQueryClient()

  useEffect(() => {
    return subscribeReceiveNotification((payload) => {
      applyRealtimeNotification(queryClient, payload)
    })
  }, [queryClient])

  useEffect(() => {
    return subscribeNotificationConnectionState((_state, detail) => {
      if (detail === 'reconnected') {
        refreshNotificationQueries(queryClient)
      }
    })
  }, [queryClient])

  useEffect(() => {
    function onSessionEnded() {
      clearNotificationQueryCache(queryClient)
    }

    window.addEventListener('earnmate:session-ended', onSessionEnded)
    return () => {
      window.removeEventListener('earnmate:session-ended', onSessionEnded)
    }
  }, [queryClient])
}

export function emitSessionEnded() {
  window.dispatchEvent(new Event('earnmate:session-ended'))
}
