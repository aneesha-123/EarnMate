import type { NotificationListItem } from '../../../services/notificationService'

type NotificationItemProps = {
  notification: NotificationListItem
  onSelect: (notification: NotificationListItem) => void
}

function parseApiDate(value: string) {
  // API returns UTC datetime2 without offset; treat bare values as UTC.
  if (/Z$|[+-]\d{2}:\d{2}$/.test(value)) return new Date(value)
  return new Date(`${value}Z`)
}

function formatNotificationWhen(value: string) {
  const date = parseApiDate(value)
  if (Number.isNaN(date.getTime())) return value

  const now = Date.now()
  const diffMs = now - date.getTime()
  const minute = 60_000
  const hour = 60 * minute
  const day = 24 * hour

  if (diffMs < minute) return 'Just now'
  if (diffMs < hour) return `${Math.floor(diffMs / minute)}m ago`
  if (diffMs < day) return `${Math.floor(diffMs / hour)}h ago`

  return date.toLocaleString(undefined, {
    month: 'short',
    day: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  })
}

function TypeIcon({ type }: { type: string }) {
  const key = type.trim().toLowerCase()
  const common = 'h-4 w-4'

  if (key.includes('hire') || key.includes('hired')) {
    return (
      <svg viewBox="0 0 24 24" className={common} fill="none" aria-hidden="true">
        <path
          d="M9 12.5 11 14.5 15.5 10"
          stroke="currentColor"
          strokeWidth="1.8"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
        <circle cx="12" cy="12" r="8" stroke="currentColor" strokeWidth="1.8" />
      </svg>
    )
  }

  if (key.includes('offer')) {
    return (
      <svg viewBox="0 0 24 24" className={common} fill="none" aria-hidden="true">
        <path
          d="M4 8.5 12 4l8 4.5v7L12 20l-8-4.5v-7Z"
          stroke="currentColor"
          strokeWidth="1.8"
          strokeLinejoin="round"
        />
        <path d="M12 12v8" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
        <path d="m4 8.5 8 3.5 8-3.5" stroke="currentColor" strokeWidth="1.8" />
      </svg>
    )
  }

  if (key.includes('application') || key.includes('apply')) {
    return (
      <svg viewBox="0 0 24 24" className={common} fill="none" aria-hidden="true">
        <path
          d="M8 4h8a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2Z"
          stroke="currentColor"
          strokeWidth="1.8"
        />
        <path d="M9 9h6M9 13h6M9 17h4" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
      </svg>
    )
  }

  if (key.includes('remind') || key.includes('check')) {
    return (
      <svg viewBox="0 0 24 24" className={common} fill="none" aria-hidden="true">
        <circle cx="12" cy="12" r="8" stroke="currentColor" strokeWidth="1.8" />
        <path d="M12 8v4l2.5 2.5" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
      </svg>
    )
  }

  return (
    <svg viewBox="0 0 24 24" className={common} fill="none" aria-hidden="true">
      <path
        d="M6 10a6 6 0 1 1 12 0c0 4 1.5 5.5 1.5 5.5H4.5S6 14 6 10Z"
        stroke="currentColor"
        strokeWidth="1.8"
        strokeLinejoin="round"
      />
      <path d="M10 18a2 2 0 0 0 4 0" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
    </svg>
  )
}

export function NotificationItem({ notification, onSelect }: NotificationItemProps) {
  const unread = !notification.isRead

  return (
    <button
      type="button"
      onClick={() => onSelect(notification)}
      className={`flex w-full cursor-pointer gap-3 px-3 py-3 text-left transition-colors hover:bg-slate-50 ${
        unread ? 'bg-brand-50/60' : 'bg-white'
      }`}
    >
      <span
        className={`mt-0.5 flex h-8 w-8 shrink-0 items-center justify-center rounded-full ${
          unread ? 'bg-brand-100 text-brand-700' : 'bg-slate-100 text-slate-500'
        }`}
      >
        <TypeIcon type={notification.type} />
      </span>
      <span className="min-w-0 flex-1">
        <span className="flex items-start gap-2">
          <span
            className={`block truncate text-sm ${
              unread ? 'font-bold text-slate-900' : 'font-semibold text-slate-700'
            }`}
          >
            {notification.title}
          </span>
          {unread ? (
            <span className="mt-1.5 h-2 w-2 shrink-0 rounded-full bg-brand-600" aria-hidden="true" />
          ) : null}
        </span>
        <span className="mt-0.5 line-clamp-2 block text-xs leading-4 text-slate-500">
          {notification.message}
        </span>
        <span className="mt-1 block text-[11px] font-medium text-slate-400">
          {formatNotificationWhen(notification.createdAt)}
        </span>
      </span>
    </button>
  )
}
