import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { AuthHeader } from '../../../Components/layout/AuthHeader'

export function RecoveryLayout({
  children,
  showLoginLink = true,
}: {
  children: ReactNode
  showLoginLink?: boolean
}) {
  return (
    <div className="flex min-h-screen flex-col bg-surface font-sans text-slate-900">
      <AuthHeader />
      <main className="mx-auto grid w-full max-w-7xl flex-1 items-center gap-12 px-6 py-10 lg:grid-cols-12 lg:px-12">
        <section className="space-y-6 lg:col-span-7">
          <p className="text-[11px] font-bold uppercase tracking-[0.18em] text-brand-600">
            Account security & recovery
          </p>
          <h1 className="text-4xl font-extrabold leading-tight tracking-tight lg:text-5xl">
            Recover <span className="text-brand-600">access securely.</span>
          </h1>
          <p className="max-w-2xl text-lg text-slate-600">
            Reset the password for your EarnMate account so you can get back to clash-free shifts, escrow contracts, and campus credentials.
          </p>
          <div className="grid gap-3 sm:grid-cols-2">
            <article className="rounded-xl border border-slate-100 bg-white p-4 shadow-sm">
              <p className="text-xs font-bold">Encrypted credential shield</p>
              <p className="mt-1 text-[11px] text-slate-500">Reset codes are hashed in the database.</p>
            </article>
            <article className="rounded-xl border border-slate-100 bg-white p-4 shadow-sm">
              <p className="text-xs font-bold">Five-minute code</p>
              <p className="mt-1 text-[11px] text-slate-500">The email code expires after 5 minutes.</p>
            </article>
            <article className="rounded-xl border border-slate-100 bg-white p-4 shadow-sm">
              <p className="text-xs font-bold">Local development inbox</p>
              <p className="mt-1 text-[11px] text-slate-500">Read the code in smtp4dev or Mailpit.</p>
            </article>
            <article className="rounded-xl border border-slate-100 bg-white p-4 shadow-sm">
              <p className="text-xs font-bold">Session revoke on reset</p>
              <p className="mt-1 text-[11px] text-slate-500">Active refresh tokens are revoked after a successful reset.</p>
            </article>
          </div>
        </section>

        <div className="lg:col-span-5">
          <section className="w-full space-y-6 rounded-3xl border border-slate-200/90 bg-white p-6 shadow-xl shadow-slate-200/50 sm:p-8">
            {children}
            {showLoginLink && (
              <div className="flex justify-end border-t border-slate-100 pt-4">
                <Link to="/login" className="text-sm font-semibold text-brand-700 hover:text-brand-600">
                  Back to Sign In
                </Link>
              </div>
            )}
          </section>
        </div>
      </main>
    </div>
  )
}
