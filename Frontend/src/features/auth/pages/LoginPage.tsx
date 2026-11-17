import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { AuthHeader } from '../../../Components/layout/AuthHeader'
import { AuthFormCard } from '../components/AuthFormCard'
import { useMutation } from '@tanstack/react-query'
import { login, readApiError } from '../../../services/authService'
import { validateLogin, type FieldError } from '../validation'
import studentsHero from '../../../assets/students-hero-shaped.png'

const benefits = [
  'Zero exam clash – routine guard',
  'Flexible hours – study friendly',
  'Verified shops – trusted & safe',
]

export function LoginPage() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [message, setMessage] = useState('')
  const [errors, setErrors] = useState<FieldError>({})
  const navigate = useNavigate()

  const loginMutation = useMutation({
    mutationFn: () => login(email, password),
    onSuccess: (data) => {
      if (data.token) localStorage.setItem('earnmate_token', data.token)
      if (data.refreshToken) localStorage.setItem('earnmate_refresh_token', data.refreshToken)

      if (data.role === 'Student') {
        navigate('/student/dashboard')
        return
      }
      if (data.role === 'Employer') {
        navigate('/employer/dashboard')
        return
      }
      setMessage(`Logged in. User id ${data.userId}`)
    },
    onError: (error) => {
      setMessage(readApiError(error))
    },
  })

  return (
    <div className="flex min-h-screen flex-col overflow-x-hidden bg-surface text-slate-900">
      <AuthHeader />
      <main className="mx-auto grid w-full max-w-6xl flex-1 content-center items-center gap-6 px-5 py-4 sm:px-8 lg:grid-cols-[minmax(0,1fr)_minmax(240px,300px)] lg:gap-8 lg:px-10">
        <section id="about" className="grid min-w-0 items-center gap-3 lg:grid-cols-[minmax(0,1.15fr)_minmax(0,0.85fr)] lg:gap-0">
          <div className="min-w-0 rounded-none border-none bg-transparent shadow-none lg:-ml-16">
            <img
              src={studentsHero}
              alt="Students reviewing campus shifts together"
              className="block h-auto w-full max-h-72 rounded-none border-none bg-transparent object-contain object-left shadow-none sm:max-h-80 md:max-h-96 lg:max-h-[26rem]"
            />
          </div>
          <div className="relative z-10 min-w-0 space-y-3 text-left lg:-ml-6">
            <h1 className="text-left text-2xl font-extrabold leading-tight tracking-tight sm:text-[1.55rem] lg:text-[1.7rem]">
              <span className="block text-[#16324f]">Earn while you learn.</span>
              <span className="block text-brand-700">Clash-free shifts near your campus.</span>
            </h1>
            <p className="max-w-[17rem] pl-8 text-left text-sm leading-5 text-slate-600">
              Connect with verified local shops across the Kathmandu Valley.
            </p>
            <div className="space-y-3 pl-16 text-left">
              <ul className="space-y-2">
                {benefits.map((item) => (
                  <li key={item} className="flex items-center justify-start gap-2 text-sm font-medium text-slate-700">
                    <span className="flex h-4 w-4 shrink-0 items-center justify-center rounded-full bg-emerald-500 text-[9px] font-bold text-white">
                      ✓
                    </span>
                    {item}
                  </li>
                ))}
              </ul>
              <p className="font-script text-3xl leading-none text-brand-600">
                Your Skills. Our Community.
              </p>
            </div>
          </div>
        </section>

        <div className="mx-auto w-full min-w-0 max-w-[340px]">
          <AuthFormCard
            title="Welcome back"
            subtitle="Sign in to manage your shifts"
            submitLabel={loginMutation.isPending ? 'Signing in...' : 'Sign in'}
            pending={loginMutation.isPending}
            onSubmit={(event) => {
              event.preventDefault()
              const nextErrors = validateLogin(email, password)
              setErrors(nextErrors)
              if (Object.keys(nextErrors).length > 0) return
              loginMutation.mutate()
            }}
          >
            <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
              College email or phone
              <input
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none"
                placeholder="scholar@campus.edu.np or 98xxxxxxxx"
              />
              {errors.email && <p className="text-sm font-medium text-rose-600">{errors.email}</p>}
            </label>
            <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
              Password
              <input
                type="password"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none"
              />
              {errors.password && <p className="text-sm font-medium text-rose-600">{errors.password}</p>}
            </label>
            {message && <p className="text-sm font-medium text-rose-600">{message}</p>}
            <p className="flex flex-wrap items-center gap-x-2 text-xs text-slate-500">
              <span>
                New here?{' '}
                <Link to="/register" className="font-semibold text-brand-700">
                  Create an account
                </Link>
              </span>
              {/* <span className="text-slate-300">|</span> */}
              <Link to="/forgot-password" className="font-semibold text-brand-700">
                Forgot password
              </Link>
            </p>
          </AuthFormCard>
        </div>
      </main>
    </div>
  )
}
