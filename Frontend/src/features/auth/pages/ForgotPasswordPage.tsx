import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { RecoveryLayout } from '../components/RecoveryLayout'
import { forgotPassword, readApiError } from '../../../services/authService'
import { validateForgotContact } from '../validation'

export function ForgotPasswordPage() {
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [notice, setNotice] = useState('')

  const sendCode = useMutation({
    mutationFn: () => forgotPassword(email.trim()),
    onSuccess: () => {
      navigate('/forgot-password/verify', { state: { email: email.trim() } })
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    const emailError = validateForgotContact(email)
    if (emailError) {
      setNotice(emailError)
      return
    }
    setNotice('')
    sendCode.mutate()
  }

  return (
    <RecoveryLayout>
      <div className="space-y-1.5">
        <h2 className="text-2xl font-bold tracking-tight text-slate-900">Reset your password</h2>
        <p className="text-sm text-slate-500">
          Enter the email address on your EarnMate account. If it is registered, we will send a 6-digit code.
        </p>
      </div>
      <form className="space-y-4" onSubmit={onSubmit}>
        <label className="block space-y-1.5 text-xs font-bold text-slate-700">
          Email address
          <input
            type="email"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            placeholder="scholar@campus.edu.np"
            autoComplete="email"
            className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900 outline-none"
          />
        </label>
        {notice && <p className="text-sm font-medium text-rose-600">{notice}</p>}
        <button
          type="submit"
          disabled={sendCode.isPending}
          className="w-full cursor-pointer rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white disabled:cursor-not-allowed disabled:opacity-60"
        >
          {sendCode.isPending ? 'Sending...' : 'Send reset code'}
        </button>
      </form>
    </RecoveryLayout>
  )
}
