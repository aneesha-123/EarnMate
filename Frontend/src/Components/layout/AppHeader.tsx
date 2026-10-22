import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { logout as logoutSession } from '../../services/authService'

type AppHeaderProps = {
  name?: string
}

const navItems = ['Search jobs', 'Dashboard', 'My Applications', 'Connections', 'Profile']

export function AppHeader({ name }: AppHeaderProps) {
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)
  const initials = name
    ?.split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('') || 'EM'

  async function logout() {
    try {
      await logoutSession()
    } finally {
      localStorage.removeItem('earnmate_token')
      localStorage.removeItem('earnmate_refresh_token')
      navigate('/login')
    }
  }

  return (
    <header className="sticky top-0 z-40 border-b border-slate-200/80 bg-white font-sans">
      <div className="mx-auto flex max-w-7xl items-center gap-6 px-6 py-3 lg:px-10">
        <div className="flex items-center gap-2">
          <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-tr from-brand-700 to-indigo-500 text-sm font-extrabold text-white">
            EM
          </span>
          <span className="text-lg font-extrabold tracking-tight text-slate-900">
            Earn<span className="text-brand-600">Mate</span>
          </span>
        </div>

        <label className="hidden min-w-0 flex-1 md:block">
          <input
            readOnly
            placeholder="Search jobs, skills, or companies"
            className="w-full rounded-full border border-slate-200 bg-slate-50 px-4 py-2 font-sans text-sm font-normal text-slate-500 outline-none placeholder:font-normal placeholder:text-slate-400"
          />
        </label>

        <nav className="hidden items-center gap-5 font-sans text-sm font-medium text-slate-500 lg:flex">
          {navItems.map((item) => (
            <span key={item} className={item === 'Profile' ? 'text-brand-600' : ''}>
              {item}
            </span>
          ))}
        </nav>

        <div className="relative ml-auto">
          <button
            type="button"
            onClick={() => setMenuOpen((open) => !open)}
            className="flex items-center gap-2 rounded-full border border-slate-200 py-1 pl-1 pr-3 font-sans text-sm font-medium text-slate-700"
          >
            <span className="flex h-8 w-8 items-center justify-center rounded-full bg-brand-100 text-xs font-bold text-brand-700">
              {initials}
            </span>
            <span className="max-w-32 truncate">{name ?? 'Profile'}</span>
          </button>
          {menuOpen && (
            <div className="absolute right-0 mt-2 w-40 rounded-xl border border-slate-200 bg-white p-2 shadow-lg">
              <button
                type="button"
                onClick={logout}
                className="w-full rounded-lg px-3 py-2 text-left font-sans text-sm font-medium text-slate-700 hover:bg-slate-50"
              >
                Logout
              </button>
            </div>
          )}
        </div>
      </div>
    </header>
  )
}
