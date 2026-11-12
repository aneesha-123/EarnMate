import type { NotificationListItem } from '../../../services/notificationService'
import { NotificationList } from './NotificationList'

type NotificationDropdownProps = {
  open: boolean
  items: NotificationListItem[]
  loading: boolean
  error: string | null
  unreadCount: number
  page: number
  totalPages: number
  markAllPending: boolean
  onMarkAllRead: () => void
  onPageChange: (page: number) => void
  onSelect: (notification: NotificationListItem) => void
  onRetry: () => void
  onClose: () => void
}

export function NotificationDropdown({
  open,
  items,
  loading,
  error,
  unreadCount,
  page,
  totalPages,
  markAllPending,
  onMarkAllRead,
  onPageChange,
  onSelect,
  onRetry,
  onClose,
}: NotificationDropdownProps) {
  if (!open) return null

  return (
    <div
      role="dialog"
      aria-label="Notifications"
      className="absolute right-0 z-50 mt-2 w-[min(22rem,calc(100vw-1.5rem))] overflow-hidden rounded-xl border border-slate-200 bg-white shadow-lg"
    >
      <div className="flex items-center justify-between gap-2 border-b border-slate-100 px-3 py-2.5">
        <p className="font-sans text-sm font-bold text-slate-900">Notifications</p>
        <div className="flex items-center gap-1">
          {unreadCount > 0 ? (
            <button
              type="button"
              disabled={markAllPending}
              onClick={onMarkAllRead}
              className="cursor-pointer rounded-md px-2 py-1 text-xs font-medium text-brand-700 hover:bg-brand-50 disabled:opacity-50"
            >
              Mark all read
            </button>
          ) : null}
          <button
            type="button"
            onClick={onClose}
            className="cursor-pointer rounded-md px-2 py-1 text-xs font-medium text-slate-500 hover:bg-slate-50 hover:text-slate-700"
          >
            Close
          </button>
        </div>
      </div>
      <NotificationList
        items={items}
        loading={loading}
        error={error}
        onSelect={onSelect}
        onRetry={onRetry}
      />
      {totalPages > 1 && !loading && !error ? (
        <div className="flex items-center justify-between border-t border-slate-100 px-3 py-2">
          <button
            type="button"
            disabled={page <= 1}
            onClick={() => onPageChange(page - 1)}
            className="cursor-pointer rounded-md px-2 py-1 text-xs font-medium text-slate-600 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-40"
          >
            Previous
          </button>
          <span className="text-[11px] font-medium text-slate-500">
            Page {page} of {totalPages}
          </span>
          <button
            type="button"
            disabled={page >= totalPages}
            onClick={() => onPageChange(page + 1)}
            className="cursor-pointer rounded-md px-2 py-1 text-xs font-medium text-slate-600 hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-40"
          >
            Next
          </button>
        </div>
      ) : null}
    </div>
  )
}
