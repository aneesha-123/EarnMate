import { useEffect, useState } from 'react'
import { HubConnectionState } from '@microsoft/signalr'
import {
  getNotificationConnectionState,
  startNotificationConnection,
  stopNotificationConnection,
  subscribeNotificationConnectionState,
  syncNotificationConnectionForCurrentUser,
} from '../services/notificationConnection'

/**
 * Owns one consumer slot for the shared SignalR connection.
 * StrictMode: start → cleanup stop → start again without leaving duplicates.
 */
export function useNotificationConnection(enabled = true) {
  const [state, setState] = useState<HubConnectionState>(getNotificationConnectionState)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => subscribeNotificationConnectionState((next) => setState(next)), [])

  useEffect(() => {
    if (!enabled) {
      return
    }

    let cancelled = false

    void (async () => {
      try {
        await startNotificationConnection()
        if (!cancelled) setError(null)
      } catch (err) {
        if (!cancelled) {
          setError(err instanceof Error ? err.message : 'SignalR connection failed')
        }
      }
    })()

    function onStorage(event: StorageEvent) {
      if (event.key === 'earnmate_token') {
        void syncNotificationConnectionForCurrentUser().catch(() => {
          /* start failures are surfaced via state listeners / next mount */
        })
      }
    }

    window.addEventListener('storage', onStorage)

    return () => {
      cancelled = true
      window.removeEventListener('storage', onStorage)
      void stopNotificationConnection()
    }
  }, [enabled])

  return { state, error }
}
