import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { readApiError } from '../../../services/authService'
import type { NotificationListItem } from '../../../services/notificationService'
import {
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
  useNotificationList,
  useUnreadNotificationCount,
} from '../hooks/useNotificationQueries'
import {
  resolveNotificationPath,
  type NotificationAudience,
} from '../notificationNavigation'
import { NotificationDropdown } from './NotificationDropdown'

type NotificationBellProps = {
  audience: NotificationAudience
}

const PAGE_SIZE = 10

export function NotificationBell({ audience }: NotificationBellProps) {
  const navigate = useNavigate()
  const rootRef = useRef<HTMLDivElement>(null)
  const [open, setOpen] = useState(false)
  const [page, setPage] = useState(1)

  const unreadQuery = useUnreadNotificationCount()
  const listQuery = useNotificationList(page, PAGE_SIZE, { enabled: open })
  const markRead = useMarkNotificationRead()
  const markAllRead = useMarkAllNotificationsRead()

  useEffect(() => {
    if (!open) {
      setPage(1)
    }
  }, [open])

  useEffect(() => {
    if (!open) return

    function onPointerDown(event: MouseEvent) {
      const target = event.target as Node | null
      if (rootRef.current && target && !rootRef.current.contains(target)) {
        setOpen(false)
      }
    }

    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') setOpen(false)
    }

    document.addEventListener('mousedown', onPointerDown)
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('mousedown', onPointerDown)
      document.removeEventListener('keydown', onKeyDown)
    }
  }, [open])

  const unreadCount = unreadQuery.data ?? 0
  const badgeLabel = unreadCount > 9 ? '9+' : String(unreadCount)
  const totalCount = listQuery.data?.totalCount ?? 0
  const totalPages = Math.max(1, Math.ceil(totalCount / PAGE_SIZE))

  async function handleSelect(notification: NotificationListItem) {
    if (!notification.isRead) {
      try {
        await markRead.mutateAsync(notification.id)
      } catch {
        // Navigation still proceeds; sync hook / refetch reconciles.
      }
    }

    const path = resolveNotificationPath(notification, audience)
    setOpen(false)
    if (path) {
      navigate(path)
    }
  }

  return (
    <div ref={rootRef} className="relative">
      <button
        type="button"
        aria-label={unreadCount > 0 ? `Notifications, ${unreadCount} unread` : 'Notifications'}
        aria-expanded={open}
        aria-haspopup="dialog"
        onClick={() => setOpen((value) => !value)}
        className="relative flex h-9 w-9 cursor-pointer items-center justify-center rounded-full border border-slate-200 bg-white text-slate-600 transition hover:bg-slate-50 hover:text-brand-700"
      >
        <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" aria-hidden="true">
          <path
            d="M6 10a6 6 0 1 1 12 0c0 4 1.5 5.5 1.5 5.5H4.5S6 14 6 10Z"
            stroke="currentColor"
            strokeWidth="1.8"
            strokeLinejoin="round"
          />
          <path
            d="M10 18a2 2 0 0 0 4 0"
            stroke="currentColor"
            strokeWidth="1.8"
            strokeLinecap="round"
          />
        </svg>
        {unreadCount > 0 ? (
          <span className="absolute -right-1 -top-1 flex h-4 min-w-4 items-center justify-center rounded-full bg-brand-600 px-1 text-[10px] font-bold leading-none text-white">
            {badgeLabel}
          </span>
        ) : null}
      </button>

      <NotificationDropdown
        open={open}
        items={listQuery.data?.items ?? []}
        loading={listQuery.isPending || (listQuery.isFetching && !listQuery.data)}
        error={listQuery.isError ? readApiError(listQuery.error) : null}
        unreadCount={unreadCount}
        page={page}
        totalPages={totalPages}
        markAllPending={markAllRead.isPending}
        onMarkAllRead={() => {
          void markAllRead.mutateAsync()
        }}
        onPageChange={setPage}
        onSelect={(notification) => {
          void handleSelect(notification)
        }}
        onRetry={() => {
          void listQuery.refetch()
        }}
        onClose={() => setOpen(false)}
      />
    </div>
  )
}
