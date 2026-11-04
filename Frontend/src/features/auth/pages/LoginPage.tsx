import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AuthHeader } from '../../../Components/layout/AuthHeader'
import { AuthFormCard } from '../components/AuthFormCard'
import { RoleToggle } from '../components/RoleToggle'
import { useMutation } from '@tanstack/react-query'
import { login,readApiError } from '../../../services/authService'
import { validateLogin, type FieldError } from '../validation'
import { useNavigate } from 'react-router-dom'

export function LoginPage() {
  const [role, setRole] = useState<'student' | 'employer'>('student')
  const [email,setEmail] = useState('')
  const [password,setPassword] = useState('')
  const [message,setMessage] = useState('')
  const [errors, setErrors] = useState<FieldError>({}) 
  const navigate = useNavigate()

  const loginMutation = useMutation({
  mutationFn: () => login(email, password),

  onSuccess: (data) => {

    if(data.token) localStorage.setItem('earnmate_token',data.token)
    if(data.refreshToken) localStorage.setItem('earnmate_refresh_token', data.refreshToken)

    if(data.role === 'Student'){
        navigate('/studentProfile')
        return
    }
    if (data.role === 'Employer') {
        navigate('/employerProfile')
        return
      }
    setMessage(`Logged in. User id ${data.userId}`)
  },

  onError: (error) => {
   setMessage(readApiError(error))
  },
})

  return (
    <div className="flex min-h-screen flex-col bg-surface font-sans text-slate-900">
      <AuthHeader />
      <main className="mx-auto grid w-full max-w-7xl flex-1 items-center gap-12 px-6 py-10 lg:grid-cols-12 lg:px-12">
        <section className="space-y-6 lg:col-span-7">
          <h1 className="text-4xl font-extrabold leading-tight tracking-tight lg:text-5xl">
            Earn while you learn. <br />
            <span className="text-brand-600">Clash-free shifts</span> near your campus.
          </h1>
          <p className="max-w-2xl text-lg text-slate-600">
            Connecting scholars with verified local shops across the Kathmandu Valley.
          </p>
          <div className="grid gap-3 sm:grid-cols-3">
            <article className="rounded-xl border border-slate-100 bg-slate-50 p-3">
              <p className="text-xs font-bold">Zero exam clash</p>
              <p className="text-[11px] text-slate-500">Routine guard schedule match</p>
            </article>
            <article className="rounded-xl border border-slate-100 bg-slate-50 p-3">
              <p className="text-xs font-bold">Escrow vault</p>
              <p className="text-[11px] text-slate-500">Pay held until the shift is done</p>
            </article>
            <article className="rounded-xl border border-slate-100 bg-slate-50 p-3">
              <p className="text-xs font-bold">Verified shops</p>
              <p className="text-[11px] text-slate-500">Businesses checked before posting</p>
            </article>
          </div>
        </section>
        <div className="lg:col-span-5">
          <AuthFormCard
            title="Welcome back"
            subtitle={role === 'student' ? 'Sign in to manage your hourly shifts' : 'Sign in to manage your shop shifts'}
            submitLabel={loginMutation.isPending ? 'Signing in...' : 'Sign in'}
            pending={loginMutation.isPending}
            onSubmit={(event) => {
                event.preventDefault()

                const nextErrors = validateLogin(email,password)
                                    setErrors(nextErrors)
                                    if(Object.keys(nextErrors).length > 0) return
                

                loginMutation.mutate()
            }}
          >
            <RoleToggle role={role} onChange={setRole} />
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              College email or phone
              <input type="email" value={email} onChange={(event)=>setEmail(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900" placeholder="scholar@campus.edu.np or 98xxxxxxxx" />
              {errors.email && <p className="text-sm font-medium text-rose-600">{errors.email}</p>}
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Password
              <input type="password" value={password} onChange={(event)=>setPassword(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900" />
              {errors.password && <p className="text-sm font-medium text-rose-600">{errors.password}</p>}
            </label>
            {message && (
              <p className="text-sm font-medium text-rose-600">{message}</p>
            )}
            <p className="text-sm text-slate-500">
              New here? <Link to="/register" className="font-semibold text-brand-600">Create an account</Link>
            </p>
            <p className="text-sm text-slate-500">
              <Link to="/forgot-password" className="font-semibold text-brand-600">Forgot password</Link>
            </p>
          </AuthFormCard>
        </div>
      </main>
    </div>
  )
}