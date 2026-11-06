import { useState, type FormEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { RecoveryLayout } from '../components/RecoveryLayout'
import { readApiError, resetPassword } from '../../../services/authService'
import { validateResetPassword } from '../validation'

export function ResetPasswordPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const state = location.state as { email?: string; resetToken?: string } | null
  const email = state?.email?.trim() ?? ''
  const resetToken = state?.resetToken ?? ''
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [showConfirm, setShowConfirm] = useState(false)
  const [notice, setNotice] = useState('')
  const [done, setDone] = useState(false)

  const updatePassword = useMutation({
    mutationFn: () => resetPassword(resetToken, password, confirmPassword),
    onSuccess: () => {
      setNotice('')
      setDone(true)
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  if (!resetToken) return <Navigate to="/forgot-password" replace />

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    const passwordError = validateResetPassword(password, confirmPassword)
    if (passwordError) {
      setNotice(passwordError)
      return
    }
    setNotice('')
    updatePassword.mutate()
  }

  if (done) {
    return (
      <RecoveryLayout showLoginLink={false}>
        <div className="space-y-1.5">
          <h2 className="text-2xl font-bold tracking-tight text-slate-900">Password updated</h2>
          <p className="text-sm text-slate-500">
            Sign in again with your new password{email ? ` for ${email}` : ''}.
          </p>
        </div>
        <button
          type="button"
          onClick={() => navigate('/login')}
          className="inline-flex w-full cursor-pointer items-center justify-center rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white"
        >
          Back to Sign In
        </button>
      </RecoveryLayout>
    )
  }

  return (
    <RecoveryLayout>
      <div className="space-y-1.5">
        <h2 className="text-2xl font-bold tracking-tight text-slate-900">Create a new password</h2>
        <p className="text-sm text-slate-500">
          Choose a new password{email ? ` for ${email}` : ''}.
        </p>
      </div>
      <form className="space-y-4" onSubmit={onSubmit}>
        <PasswordField
          label="New password"
          value={password}
          shown={showPassword}
          autoComplete="new-password"
          onChange={setPassword}
          onToggle={() => setShowPassword((current) => !current)}
        />
        <PasswordField
          label="Confirm password"
          value={confirmPassword}
          shown={showConfirm}
          autoComplete="new-password"
          onChange={setConfirmPassword}
          onToggle={() => setShowConfirm((current) => !current)}
        />
        <p className="text-[11px] font-medium text-slate-500">Use at least 8 characters.</p>
        {notice && <p className="text-sm font-medium text-rose-600">{notice}</p>}
        <button
          type="submit"
          disabled={updatePassword.isPending}
          className="w-full cursor-pointer rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white disabled:cursor-not-allowed disabled:opacity-60"
        >
          {updatePassword.isPending ? 'Updating...' : 'Update password'}
        </button>
      </form>
    </RecoveryLayout>
  )
}

function PasswordField({
  label,
  value,
  shown,
  autoComplete,
  onChange,
  onToggle,
}: {
  label: string
  value: string
  shown: boolean
  autoComplete: string
  onChange: (value: string) => void
  onToggle: () => void
}) {
  return (
    <label className="block space-y-1.5 text-xs font-bold text-slate-700">
      {label}
      <span className="flex rounded-xl border border-slate-200 bg-white">
        <input
          type={shown ? 'text' : 'password'}
          value={value}
          autoComplete={autoComplete}
          onChange={(event) => onChange(event.target.value)}
          className="w-full rounded-xl bg-transparent px-3 py-2.5 font-sans text-sm font-normal text-slate-900 outline-none"
        />
        <button
          type="button"
          onClick={onToggle}
          className="cursor-pointer px-3 text-xs font-semibold text-brand-700"
        >
          {shown ? 'Hide' : 'Show'}
        </button>
      </span>
    </label>
  )
}
