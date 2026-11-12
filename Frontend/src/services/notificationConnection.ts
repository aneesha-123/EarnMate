import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
  type ILogger,
} from '@microsoft/signalr'

const TOKEN_KEY = 'earnmate_token'

/** Redacts query tokens so SignalR/dev logs never print JWTs. */
class RedactingSignalRLogger implements ILogger {
  private readonly minimumLevel: LogLevel

  constructor(minimumLevel: LogLevel) {
    this.minimumLevel = minimumLevel
  }

  log(logLevel: LogLevel, message: string): void {
    if (logLevel < this.minimumLevel) return
    const safe = message.replace(/([?&]access_token=)[^&\s]+/gi, '$1[redacted]')
    const line = `[SignalR] ${safe}`
    if (logLevel >= LogLevel.Error) console.error(line)
    else if (logLevel >= LogLevel.Warning) console.warn(line)
    else console.info(line)
  }
}

function readAccessToken(): string | null {
  return localStorage.getItem(TOKEN_KEY)
}

function readUserIdFromToken(token: string | null): string | null {
  if (!token) return null
  const segment = token.split('.')[1]
  if (!segment) return null
  try {
    const padded = segment.replace(/-/g, '+').replace(/_/g, '/')
    const json = JSON.parse(atob(padded)) as { sub?: unknown }
    return typeof json.sub === 'string' || typeof json.sub === 'number'
      ? String(json.sub)
      : null
  } catch {
    return null
  }
}

export function getNotificationHubUrl(): string {
  const base = String(import.meta.env.VITE_API_BASE_URL ?? '')
    .trim()
    .replace(/\/$/, '')
  if (!base) {
    throw new Error('VITE_API_BASE_URL is not configured.')
  }
  return `${base}/hubs/notifications`
}

export const RECEIVE_NOTIFICATION_EVENT = 'ReceiveNotification'

export type NotificationRealtimePayload = {
  id: number
  title: string
  message: string
  type: string
  referenceId: number | null
  referenceType: string | null
  isRead: boolean
  createdAt: string
}

let connection: HubConnection | null = null
let boundUserId: string | null = null
let startPromise: Promise<HubConnection> | null = null
let stopPromise: Promise<void> | null = null
let consumerCount = 0
let handlersBound = false
let receiveHandlerBound = false

type StateListener = (state: HubConnectionState, detail?: string) => void
const stateListeners = new Set<StateListener>()

type ReceiveListener = (notification: NotificationRealtimePayload) => void
const receiveListeners = new Set<ReceiveListener>()

function emitState(detail?: string) {
  const state = connection?.state ?? HubConnectionState.Disconnected
  for (const listener of stateListeners) {
    listener(state, detail)
  }
}

function emitReceive(notification: NotificationRealtimePayload) {
  for (const listener of receiveListeners) {
    listener(notification)
  }
}

function logDev(message: string) {
  if (import.meta.env.DEV) {
    console.info(`[notifications] ${message}`)
  }
}

function onReceiveNotification(notification: NotificationRealtimePayload) {
  if (import.meta.env.DEV) {
    console.info('[notifications] ReceiveNotification', {
      id: notification?.id,
      title: notification?.title,
      type: notification?.type,
      createdAt: notification?.createdAt,
    })
  }
  emitReceive(notification)
}

function ensureHandlers(hub: HubConnection) {
  if (handlersBound) return
  handlersBound = true

  hub.onreconnecting((error) => {
    logDev(`reconnecting${error ? ` (${error.name})` : ''}`)
    emitState('reconnecting')
  })

  hub.onreconnected((connectionId) => {
    logDev(`reconnected id=${connectionId ?? 'n/a'}`)
    emitState('reconnected')
  })

  hub.onclose((error) => {
    logDev(`closed${error ? ` (${error.name})` : ''}`)
    // Drop the dead instance so the next start builds a fresh connection.
    if (connection === hub) {
      hub.off(RECEIVE_NOTIFICATION_EVENT, onReceiveNotification)
      receiveHandlerBound = false
      connection = null
      boundUserId = null
      handlersBound = false
    }
    emitState(error ? `closed:${error.name}` : 'closed')
  })

  if (!receiveHandlerBound) {
    hub.on(RECEIVE_NOTIFICATION_EVENT, onReceiveNotification)
    receiveHandlerBound = true
  }
}

async function waitForStop() {
  if (stopPromise) {
    await stopPromise
  }
}

async function stopInternal(reason: string) {
  await waitForStop()
  const current = connection
  if (!current) {
    boundUserId = null
    handlersBound = false
    emitState(reason)
    return
  }

  stopPromise = (async () => {
    try {
      current.off(RECEIVE_NOTIFICATION_EVENT, onReceiveNotification)
      receiveHandlerBound = false
      if (current.state !== HubConnectionState.Disconnected) {
        await current.stop()
      }
    } catch (error) {
      logDev(`stop failed (${error instanceof Error ? error.name : 'error'})`)
    } finally {
      if (connection === current) {
        connection = null
      }
      boundUserId = null
      handlersBound = false
      receiveHandlerBound = false
      startPromise = null
      stopPromise = null
      emitState(reason)
      logDev(`stopped (${reason})`)
    }
  })()

  await stopPromise
}

function buildConnection(): HubConnection {
  const hubUrl = getNotificationHubUrl()
  logDev(`building connection to ${hubUrl}`)

  const hub = new HubConnectionBuilder()
    .withUrl(hubUrl, {
      accessTokenFactory: () => readAccessToken() ?? '',
    })
    .withAutomaticReconnect()
    .configureLogging(
      new RedactingSignalRLogger(
        import.meta.env.DEV ? LogLevel.Information : LogLevel.Warning,
      ),
    )
    .build()

  ensureHandlers(hub)
  return hub
}

/**
 * Starts (or reuses) a single HubConnection for the authenticated user.
 * Safe under React StrictMode via consumer counting + serialized stop/start.
 */
export async function startNotificationConnection(): Promise<HubConnection> {
  await waitForStop()

  const token = readAccessToken()
  const userId = readUserIdFromToken(token)
  if (!token || !userId) {
    throw new Error('Notification hub requires an authenticated session.')
  }

  consumerCount += 1

  if (connection && boundUserId && boundUserId !== userId) {
    logDev(`user changed ${boundUserId} -> ${userId}; recycling connection`)
    consumerCount = Math.max(1, consumerCount)
    await stopInternal('user-changed')
  }

  if (
    connection &&
    boundUserId === userId &&
    (connection.state === HubConnectionState.Connected ||
      connection.state === HubConnectionState.Connecting ||
      connection.state === HubConnectionState.Reconnecting)
  ) {
    emitState('reuse')
    return connection
  }

  if (startPromise) {
    return startPromise
  }

  if (!connection || connection.state === HubConnectionState.Disconnected) {
    connection = buildConnection()
    boundUserId = userId
  }

  const hub = connection
  startPromise = (async () => {
    try {
      logDev('starting')
      emitState('starting')
      await hub.start()
      logDev(`connected id=${hub.connectionId ?? 'n/a'} user=${userId}`)
      emitState('connected')
      return hub
    } catch (error) {
      logDev(`start failed (${error instanceof Error ? error.name : 'error'})`)
      if (connection === hub) {
        hub.off(RECEIVE_NOTIFICATION_EVENT, onReceiveNotification)
        connection = null
        boundUserId = null
        handlersBound = false
        receiveHandlerBound = false
      }
      emitState('start-failed')
      throw error
    } finally {
      startPromise = null
    }
  })()

  try {
    return await startPromise
  } catch (error) {
    consumerCount = Math.max(0, consumerCount - 1)
    throw error
  }
}

/**
 * Releases one consumer. When the last consumer leaves (or force=true on logout),
 * the hub connection is stopped.
 */
export async function stopNotificationConnection(options?: {
  force?: boolean
}): Promise<void> {
  if (options?.force) {
    consumerCount = 0
  } else {
    consumerCount = Math.max(0, consumerCount - 1)
  }

  if (consumerCount > 0) {
    return
  }

  await stopInternal(options?.force ? 'logout' : 'release')
}

/** Reconnect if the stored JWT subject no longer matches the live connection. */
export async function syncNotificationConnectionForCurrentUser(): Promise<void> {
  const userId = readUserIdFromToken(readAccessToken())
  if (!userId) {
    await stopNotificationConnection({ force: true })
    return
  }

  if (connection && boundUserId === userId) {
    if (connection.state === HubConnectionState.Connected) return
    if (
      connection.state === HubConnectionState.Connecting ||
      connection.state === HubConnectionState.Reconnecting
    ) {
      return
    }
  }

  await stopNotificationConnection({ force: true })
  await startNotificationConnection()
}

export function getNotificationConnectionState(): HubConnectionState {
  return connection?.state ?? HubConnectionState.Disconnected
}

export function getNotificationConnectionId(): string | null {
  return connection?.connectionId ?? null
}

export function subscribeNotificationConnectionState(listener: StateListener): () => void {
  stateListeners.add(listener)
  listener(getNotificationConnectionState(), 'subscribe')
  return () => {
    stateListeners.delete(listener)
  }
}

/** App-level subscribers; the hub `.on(ReceiveNotification)` handler is registered once. */
export function subscribeReceiveNotification(listener: ReceiveListener): () => void {
  receiveListeners.add(listener)
  return () => {
    receiveListeners.delete(listener)
  }
}
