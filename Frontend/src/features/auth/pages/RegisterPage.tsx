import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AuthHeader } from '../../../Components/layout/AuthHeader'
import { AuthFormCard } from '../components/AuthFormCard'
import { RoleToggle } from '../components/RoleToggle'

export function RegisterPage() {
  const [role, setRole] = useState<'student' | 'employer'>('student')

  return (
    <div className="flex min-h-screen flex-col bg-surface font-sans text-slate-900">
      <AuthHeader />
      <main className="mx-auto grid w-full max-w-7xl flex-1 items-start gap-12 px-6 py-10 lg:grid-cols-12 lg:px-12">
        <section className="space-y-4 lg:col-span-7">
          <h1 className="text-4xl font-extrabold tracking-tight lg:text-5xl">
            Begin your <span className="text-brand-600">debt-free</span> college journey.
          </h1>
          <p className="max-w-xl text-lg text-slate-600">
            Work flexible shifts around your lecture routine across Kathmandu, Lalitpur, and Bhaktapur.
          </p>
        </section>
        <div className="lg:col-span-5">
          <AuthFormCard
            title={role === 'student' ? 'Create scholar profile' : 'Register your business'}
            subtitle="The account is created first. College and shop details come later."
            submitLabel="Create account"
            onSubmit={(event) => event.preventDefault()}
          >
            <RoleToggle role={role} onChange={setRole} />
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Full name
              <input className="w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" placeholder="Aarav Sharma" />
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Email
              <input type="email" className="w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" />
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Mobile
              <input className="w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" placeholder="98XXXXXXXX" />
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Password
              <input type="password" className="w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" />
            </label>
            <p className="text-sm text-slate-500">
              Already registered? <Link to="/login" className="font-semibold text-brand-600">Sign in</Link>
            </p>
          </AuthFormCard>
        </div>
      </main>
    </div>
  )
}