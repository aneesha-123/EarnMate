import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { NavLink, useNavigate } from 'react-router-dom'
import { logout as logoutSession } from '../../services/authService'
import { stopNotificationConnection } from '../../services/notificationConnection'
import { NotificationBell } from '../../features/notifications/components/NotificationBell'
import { clearNotificationQueryCache } from '../../features/notifications/notificationCache'
import { emitSessionEnded } from '../../features/notifications/hooks/useNotificationQuerySync'

type AppHeaderProps = {
  name?: string
  variant?: 'student' | 'employer'
  ownerName?: string
}

const studentNav = ['Search jobs', 'Dashboard', 'My Applications', 'Payouts']
const employerNav = [
  { label: 'Dashboard', to: '/employer/dashboard' },
  { label: 'Post a Shift', to: '/employer/post-shift' },
  { label: 'My Shifts', to: '/employer/shifts' },
  { label: 'Manage Roster', to: '/employer/roster' },
  { label: 'Candidates', to: '/employer/candidates' },
  { label: 'Escrow Vault', to: '/employer/escrow' },
]

export function AppHeader({
  name,
  variant = 'student',
  ownerName,
}: AppHeaderProps) {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const [menuOpen, setMenuOpen] = useState(false)
  const displayName = variant === 'employer' ? ownerName || name : name
  const initials = displayName
    ?.split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('') || 'EM'
  const profilePath = variant === 'employer' ? '/employerProfile' : '/studentProfile'

  function accountMenu() {
    if (!menuOpen) return null
    return (
      <div className="absolute right-0 mt-2 w-52 rounded-xl border border-slate-200 bg-white p-2 shadow-lg">
        <NavLink
          to={profilePath}
          onClick={() => setMenuOpen(false)}
          className={({ isActive }) =>
            `block w-full cursor-pointer rounded-lg px-3 py-2 text-left font-sans text-sm font-medium hover:bg-slate-50 ${
              isActive ? 'bg-brand-50 text-brand-700' : 'text-slate-700'
            }`
          }
        >
          Profile
        </NavLink>
        {variant === 'student' && (
          <>
            <NavLink
              to="/student/payout-account"
              onClick={() => setMenuOpen(false)}
              className={({ isActive }) =>
                `flex w-full cursor-pointer items-center gap-2 rounded-lg px-3 py-2 text-left font-sans text-sm font-medium hover:bg-slate-50 ${
                  isActive ? 'bg-brand-50 text-brand-700' : 'text-slate-700'
                }`
              }
            >
              <svg
                aria-hidden
                viewBox="0 0 24 24"
                className="h-4 w-4 shrink-0"
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
              >
                <rect x="2" y="5" width="20" height="14" rx="2" />
                <path d="M2 10h20" />
              </svg>
              Payout Account
            </NavLink>
            <NavLink
              to="/student/payouts"
              onClick={() => setMenuOpen(false)}
              className={({ isActive }) =>
                `block w-full cursor-pointer rounded-lg px-3 py-2 text-left font-sans text-sm font-medium hover:bg-slate-50 ${
                  isActive ? 'bg-brand-50 text-brand-700' : 'text-slate-700'
                }`
              }
            >
              Payouts
            </NavLink>
          </>
        )}
        <button
          type="button"
          onClick={logout}
          className="w-full cursor-pointer rounded-lg px-3 py-2 text-left font-sans text-sm font-medium text-slate-700 hover:bg-slate-50"
        >
          Logout
        </button>
      </div>
    )
  }

  async function logout() {
    try {
      await logoutSession()
    } finally {
      await stopNotificationConnection({ force: true })
      clearNotificationQueryCache(queryClient)
      emitSessionEnded()
      localStorage.removeItem('earnmate_token')
      localStorage.removeItem('earnmate_refresh_token')
      navigate('/login')
    }
  }

  if (variant === 'employer') {
    return (
      <header className="sticky top-0 z-40 border-b border-slate-200/80 bg-white font-sans">
        <div className="mx-auto flex max-w-[1440px] items-center gap-3 px-4 py-2.5 lg:px-6">
          <div className="flex shrink-0 items-center gap-2">
            <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-brand-600 text-sm font-extrabold text-white">
              EM
            </span>
            <span className="hidden text-lg font-extrabold tracking-tight text-slate-900 sm:inline">
              Earn<span className="text-brand-600">Mate</span>
            </span>
          </div>

          <nav className="flex min-w-0 flex-1 items-center gap-1 overflow-x-auto text-sm font-semibold text-slate-600">
            {employerNav.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                className={({ isActive }) =>
                  `cursor-pointer whitespace-nowrap rounded-full px-2.5 py-1.5 ${
                    isActive ? 'bg-brand-600 px-3.5 text-white' : 'hover:bg-slate-100'
                  }`
                }
              >
                {item.label}
              </NavLink>
            ))}
          </nav>

          <div className="ml-auto flex items-center gap-2 sm:gap-3">
            <NotificationBell audience="employer" />
            <NavLink
              to="/employer/post-shift"
              className="hidden cursor-pointer rounded-xl bg-brand-700 px-3.5 py-2 text-sm font-bold text-white sm:inline-flex"
            >
              Post New Shift
            </NavLink>
            <div className="relative">
              <button
                type="button"
                onClick={() => setMenuOpen((open) => !open)}
                className="flex cursor-pointer items-center gap-2 rounded-full py-1 pl-1 pr-1 text-left sm:pr-2"
              >
                <span className="hidden text-right sm:block">
                  <span className="block max-w-32 truncate text-sm font-bold text-slate-900">
                    {displayName ?? 'Owner'}
                  </span>
                  <span className="block text-[11px] font-medium text-slate-500">Shop Owner</span>
                </span>
                <span className="flex h-9 w-9 items-center justify-center rounded-full bg-brand-600 text-xs font-bold text-white">
                  {initials}
                </span>
              </button>
              {accountMenu()}
            </div>
          </div>
        </div>
      </header>
    )
  }

  return (
    <header className="sticky top-0 z-40 border-b border-slate-200/80 bg-white font-sans">
      <div className="mx-auto flex max-w-7xl items-center gap-6 px-6 py-3 lg:px-10">
        <div className="flex items-center gap-2">
          <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-brand-600 text-sm font-extrabold text-white">
            EM
          </span>
          <span className="text-lg font-extrabold tracking-tight text-slate-900">
            Earn<span className="text-brand-600">Mate</span>
          </span>
        </div>

        <nav className="ml-auto hidden items-center gap-5 font-sans text-sm font-medium text-slate-500 lg:flex">
          {studentNav.map((item) => {
            const to =
              item === 'Search jobs'
                ? '/student/jobs'
                : item === 'Dashboard'
                  ? '/student/dashboard'
                  : item === 'My Applications'
                    ? '/student/applications'
                    : item === 'Payouts'
                      ? '/student/payouts'
                      : null
            return to ? (
              <NavLink
                key={item}
                to={to}
                className={({ isActive }) =>
                  `cursor-pointer ${isActive ? 'text-brand-600' : 'hover:text-slate-700'}`
                }
              >
                {item}
              </NavLink>
            ) : (
              <span key={item}>{item}</span>
            )
          })}
        </nav>

        <div className="flex items-center gap-2 lg:ml-2">
          <NotificationBell audience="student" />
          <div className="relative">
            <button
              type="button"
              onClick={() => setMenuOpen((open) => !open)}
              className="flex cursor-pointer items-center gap-2 rounded-full border border-slate-200 py-1 pl-1 pr-3 font-sans text-sm font-medium text-slate-700"
            >
              <span className="flex h-8 w-8 items-center justify-center rounded-full bg-brand-100 text-xs font-bold text-brand-700">
                {initials}
              </span>
              <span className="max-w-32 truncate">{name ?? 'Profile'}</span>
            </button>
            {accountMenu()}
          </div>
        </div>
      </div>
    </header>
  )
}
