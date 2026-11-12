import type { NotificationListItem } from '../../../services/notificationService'
import { NotificationItem } from './NotificationItem'

type NotificationListProps = {
  items: NotificationListItem[]
  loading: boolean
  error: string | null
  onSelect: (notification: NotificationListItem) => void
  onRetry: () => void
}

export function NotificationList({
  items,
  loading,
  error,
  onSelect,
  onRetry,
}: NotificationListProps) {
  if (loading) {
    return (
      <div className="space-y-3 px-3 py-4" aria-busy="true">
        {[0, 1, 2].map((row) => (
          <div key={row} className="flex animate-pulse gap-3">
            <div className="h-8 w-8 rounded-full bg-slate-100" />
            <div className="flex-1 space-y-2">
              <div className="h-3 w-[66%] rounded bg-slate-100" />
              <div className="h-3 w-full rounded bg-slate-100" />
              <div className="h-2.5 w-[33%] rounded bg-slate-100" />
            </div>
          </div>
        ))}
      </div>
    )
  }

  if (error) {
    return (
      <div className="px-4 py-8 text-center">
        <p className="text-sm font-medium text-slate-700">Couldn’t load notifications</p>
        <p className="mt-1 text-xs text-slate-500">{error}</p>
        <button
          type="button"
          onClick={onRetry}
          className="mt-3 cursor-pointer rounded-lg bg-brand-600 px-3 py-1.5 text-xs font-bold text-white"
        >
          Try again
        </button>
      </div>
    )
  }

  if (items.length === 0) {
    return (
      <div className="px-4 py-10 text-center">
        <p className="text-sm font-semibold text-slate-700">You’re all caught up</p>
        <p className="mt-1 text-xs text-slate-500">New shift updates will show up here.</p>
      </div>
    )
  }

  return (
    <div className="max-h-80 divide-y divide-slate-100 overflow-y-auto">
      {items.map((notification) => (
        <NotificationItem
          key={notification.id}
          notification={notification}
          onSelect={onSelect}
        />
      ))}
    </div>
  )
}
