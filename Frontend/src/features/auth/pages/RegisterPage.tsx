import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AuthHeader } from '../../../Components/layout/AuthHeader'
import { AuthFormCard } from '../components/AuthFormCard'
import { RoleToggle } from '../components/RoleToggle'
import { useMutation } from '@tanstack/react-query'
import { isAxiosError } from 'axios'
import { register,readApiError } from '../../../services/authService'
import { validateRegister, type FieldError } from '../validation'
  type Role = 'student' | 'employer'

export function RegisterPage() {
   const [role, setRole] = useState<'student' | 'employer'>('student')
   const [fullName, setFullName] = useState('')
    const [email, setEmail] = useState('')
    const [phone, setPhone] = useState('')
    const [password, setPassword] = useState('')
    const [message, setMessage] = useState('')
    const[errors,setErrors] = useState<FieldError>({})
    const roleMode = role === 'student' ? 1 : 2

    const registerMutation = useMutation({
    mutationFn: () =>
        register(
        email,
        phone || null,
        password,
        roleMode
        ),

    onSuccess: (data) => {
        setMessage(`Registered successfully. User id ${data.userId}`)
    },

    onError: (error) => {
               setMessage(readApiError(error))
    },
    })
  return (
    <div className="flex min-h-screen flex-col bg-surface font-sans text-slate-900">
      <AuthHeader />
      <main className="mx-auto grid w-full max-w-7xl flex-1 items-start gap-12 px-6 py-10 lg:grid-cols-12 lg:px-12">
         <section className="flex flex-col gap-6 lg:col-span-7">
  <div className="space-y-3">
    <span className="inline-flex rounded-full bg-brand-100 px-3 py-1 text-xs font-semibold text-brand-700">
      Collegiate Workforce Initiative • Kathmandu Valley
    </span>
    <h1 className="text-4xl font-extrabold tracking-tight lg:text-5xl">
      Begin your <span className="text-brand-600">debt-free</span> college journey.
    </h1>
    <p className="max-w-xl text-lg text-slate-600">
      Work flexible micro-shifts around your lecture routine across Kathmandu, Lalitpur, and Bhaktapur.
    </p>
  </div>

  <div className="grid gap-4 md:grid-cols-3">
    <article className="rounded-xl bg-white p-4 shadow-sm">
      <p className="text-sm font-bold">Zero Exam Clashes</p>
      <p className="mt-1 text-xs text-slate-500">
        Timetable sync blocks shifts during TU, KU, and Pokhara midterms and finals.
      </p>
    </article>
    <article className="rounded-xl bg-white p-4 shadow-sm">
      <p className="text-sm font-bold">Protected Wage Escrow</p>
      <p className="mt-1 text-xs text-slate-500">
        Pre-funded shifts paid to eSewa, Khalti, or bank after the shift is verified.
      </p>
    </article>
    <article className="rounded-xl bg-white p-4 shadow-sm">
      <p className="text-sm font-bold">Legal 20hr/wk Ceiling</p>
      <p className="mt-1 text-xs text-slate-500">
        Nepal Labor Act 2074 guardrails keep study hours protected during semester.
      </p>
    </article>
  </div>

  <div className="rounded-xl bg-brand-50 p-4">
    <p className="text-[11px] font-bold uppercase tracking-wider text-slate-500">
      Verified Student Roster from Top Campuses
    </p>
    <div className="mt-3 flex flex-wrap gap-2">
      {['IOE Pulchowk', 'Apex College', 'KUSOM Balkumari', 'Patan Multiple Campus', "St. Xavier's College", 'Amrit Science (ASCOL)'].map((campus) => (
        <span key={campus} className="rounded-lg bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 shadow-sm">
          {campus}
        </span>
      ))}
    </div>
  </div>

  <article className="flex flex-col gap-4 rounded-xl bg-white p-5 shadow-sm sm:flex-row sm:items-center">
    <div className="flex h-16 w-16 shrink-0 items-center justify-center rounded-full bg-brand-100 text-sm font-bold text-brand-700">
      AS
    </div>
    <div>
      <p className="text-sm italic text-slate-800">
        “I cover my rent in Sanepa and exam fees without missing a single engineering lab or tutorial session.”
      </p>
      <p className="mt-2 text-xs text-slate-500">
        <span className="font-bold text-slate-800">Aarav S.</span> • B.E. Electronics, Pulchowk Campus
      </p>
    </div>
  </article>

  <article className="flex items-center justify-between rounded-xl bg-white p-4 shadow-sm">
    <div className="flex items-center gap-3">
      <div className="flex -space-x-2">
        <span className="flex h-9 w-9 items-center justify-center rounded-full bg-brand-600 text-xs font-bold text-white">KU</span>
        <span className="flex h-9 w-9 items-center justify-center rounded-full bg-emerald-700 text-xs font-bold text-white">TU</span>
        <span className="flex h-9 w-9 items-center justify-center rounded-full bg-slate-600 text-xs font-bold text-white">PU</span>
      </div>
      <div>
        <p className="text-sm font-bold">1,420+ Active Scholars</p>
        <p className="text-xs text-slate-500">Working across 380 verified Kathmandu Valley outlets</p>
      </div>
    </div>
    <span className="hidden text-xs font-semibold text-brand-600 sm:inline">View Roster Map →</span>
  </article>

  <div className="rounded-xl bg-brand-50 p-4">
    <p className="text-[11px] font-bold uppercase tracking-wider text-slate-500">Academic Partners</p>
    <div className="mt-3 flex flex-wrap gap-2">
      {['TU Affiliated', 'KU Campuses', 'Pokhara University', '+2 HSEB Colleges'].map((partner) => (
        <span key={partner} className="rounded-lg bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 shadow-sm">
          {partner}
        </span>
      ))}
    </div>
  </div>
</section>
        <div className="lg:col-span-5">
          <AuthFormCard
            title={role === 'student' ? 'Create scholar profile' : 'Register your business'}
            subtitle="The account is created first. College and shop details come later."
            submitLabel={registerMutation.isPending ? 'Creating Account...':'Register Student Profile ->'}
            pending ={registerMutation.isPending}
            onSubmit={(event) =>  {
                    event.preventDefault()
                    setMessage('')

                    const nextErrors = validateRegister(email,phone,password)
                    setErrors(nextErrors)
                    if(Object.keys(nextErrors).length > 0) return

                    registerMutation.mutate()
                }}
          >
            <RoleToggle role={role} onChange={setRole} />
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Full name
              <input value={fullName}
                 onChange={(event) => setFullName(event.target.value)} className="w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" placeholder="Aarav Sharma" />
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Email
              <input type="email"
                value={email}
                onChange={(event) => setEmail(event.target.value)} className="w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" />
                  {errors.email && <p className="text-sm font-medium text-rose-600">{errors.email}</p>}
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Mobile
              <input value={phone}
                onChange={(event) => setPhone(event.target.value)} className="w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" placeholder="98XXXXXXXX" />
                  {errors.phone && <p className="text-sm font-medium text-rose-600">{errors.phone}</p>}
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Password
              <input type="password"
                value={password}
                onChange={(event) => setPassword(event.target.value)} className="w-full rounded-xl border border-slate-200 px-3 py-2.5 text-sm" />
                  {errors.password && <p className="text-sm font-medium text-rose-600">{errors.password}</p>}
            </label>
            {message && (
              <p className="text-sm font-medium text-rose-600">{message}</p>
            )}
            <p className="text-sm text-slate-500">
              Already registered? <Link to="/login" className="font-semibold text-brand-600">Sign in</Link>
            </p>
          </AuthFormCard>
        </div>
      </main>
    </div>
  )
}