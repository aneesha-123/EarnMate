import { Link, useLocation } from 'react-router-dom'

export function AuthHeader() {
  const { pathname } = useLocation()
  const onRegister = pathname === '/register'

  return (
    <header className="sticky top-0 z-40 border-b border-slate-200/80 bg-white/90 px-6 py-3.5 backdrop-blur-md lg:px-12">
      <div className="mx-auto flex max-w-7xl items-center justify-between">
        <Link to="/login" className="flex items-center gap-3">
          <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-tr from-brand-700 to-indigo-500 text-sm font-extrabold text-white">
            EM
          </span>
          <span className="text-xl font-extrabold tracking-tight text-slate-900">
            Earn<span className="text-brand-600">Mate</span>
          </span>
          <span className="hidden rounded-md border border-slate-200 bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-500 sm:inline">
            Kathmandu Valley
          </span>
        </Link>

        <nav className="flex items-center gap-3 text-sm font-semibold">
          <Link
            to="/login"
            className={
              !onRegister
                ? 'rounded-full bg-brand-600 px-4 py-2 text-white'
                : 'text-slate-600 hover:text-brand-600'
            }
          >
            Sign in
          </Link>
          <Link
            to="/register"
            className={
              onRegister
                ? 'rounded-full bg-brand-600 px-4 py-2 text-white'
                : 'text-slate-600 hover:text-brand-600'
            }
          >
            Create account
          </Link>
        </nav>
      </div>
    </header>
  )
}