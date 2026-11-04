import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { AuthHeader } from '../../../Components/layout/AuthHeader'
import {
  forgotPassword,
  readApiError,
  resendResetCode,
  resetPassword,
  verifyResetCode,
} from '../../../services/authService'
import { validateForgotContact } from '../validation'

type Step = 'contact' | 'otp' | 'reset' | 'done'

const TIMER_SECONDS = 60

function formatTimer(totalSeconds: number) {
  const minutes = Math.floor(totalSeconds / 60)
  const seconds = totalSeconds % 60
  return `${minutes}:${seconds.toString().padStart(2, '0')}`
}

export function ForgotPasswordPage() {
  const navigate = useNavigate()
  const [step, setStep] = useState<Step>('contact')
  const [contact, setContact] = useState('')
  const [otp, setOtp] = useState(['', '', '', '', '', ''])
  const [resetToken, setResetToken] = useState('')
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [notice, setNotice] = useState('')
  const [info, setInfo] = useState('')
  const [timer, setTimer] = useState(0)

  useEffect(() => {
    if (timer <= 0) return
    const id = window.setTimeout(() => setTimer((current) => current - 1), 1000)
    return () => window.clearTimeout(id)
  }, [timer])

  const sendCode = useMutation({
    mutationFn: () => forgotPassword(contact.trim()),
    onSuccess: (message) => {
      setNotice('')
      setInfo(message || 'If an account exists, a reset code was created. Check the API console log.')
      setTimer(TIMER_SECONDS)
      setStep('otp')
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  const resendCode = useMutation({
    mutationFn: () => resendResetCode(contact.trim()),
    onSuccess: (message) => {
      setNotice('')
      setInfo(message || 'New code sent. Check the API console log.')
    },
    onError: (error) => {
      setTimer(0)
      setNotice(readApiError(error))
    },
  })

  const verifyCode = useMutation({
    mutationFn: () => verifyResetCode(contact.trim(), otp.join('')),
    onSuccess: (token) => {
      setResetToken(token)
      setNotice('')
      setInfo('')
      setTimer(0)
      setStep('reset')
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  const updatePassword = useMutation({
    mutationFn: () => resetPassword(resetToken, password, confirmPassword),
    onSuccess: () => {
      setNotice('')
      setInfo('')
      setStep('done')
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  function onSendLink(event: FormEvent) {
    event.preventDefault()
    const contactError = validateForgotContact(contact)
    if (contactError) {
      setNotice(contactError)
      return
    }
    sendCode.mutate()
  }

  function onResendOtp() {
    if (timer > 0 || resendCode.isPending || !contact.trim()) return
    setNotice('')
    setInfo('')
    setOtp(['', '', '', '', '', ''])
    setTimer(TIMER_SECONDS)
    resendCode.mutate()
  }

  function onVerifyCode(event: FormEvent) {
    event.preventDefault()
    if (otp.some((digit) => !digit)) {
      setNotice('Enter the full 6-digit code.')
      return
    }
    verifyCode.mutate()
  }

  function onResetPassword(event: FormEvent) {
    event.preventDefault()
    if (!password.trim()) {
      setNotice('Enter a new password.')
      return
    }
    if (password.length < 8) {
      setNotice('Use at least 8 characters.')
      return
    }
    if (password !== confirmPassword) {
      setNotice('Passwords do not match.')
      return
    }
    updatePassword.mutate()
  }

  function updateOtp(index: number, value: string) {
    const digit = value.replace(/\D/g, '').slice(-1)
    setOtp((current) => current.map((item, i) => (i === index ? digit : item)))
  }

  return (
    <div className="flex min-h-screen flex-col bg-surface font-sans text-slate-900">
      <AuthHeader />
      <main className="mx-auto grid w-full max-w-7xl flex-1 items-center gap-12 px-6 py-10 lg:grid-cols-12 lg:px-12">
        <section className="space-y-6 lg:col-span-7">
          <p className="text-[11px] font-bold uppercase tracking-[0.18em] text-brand-600">
            Account security & recovery · Kathmandu Valley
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
              <p className="text-xs font-bold">Dual-role verification</p>
              <p className="mt-1 text-[11px] text-slate-500">Works for Student Scholars and Shop / Employer logins.</p>
            </article>
            <article className="rounded-xl border border-slate-100 bg-white p-4 shadow-sm">
              <p className="text-xs font-bold">Local development inbox</p>
              <p className="mt-1 text-[11px] text-slate-500">Read the 6-digit code from the API console log.</p>
            </article>
            <article className="rounded-xl border border-slate-100 bg-white p-4 shadow-sm">
              <p className="text-xs font-bold">Session revoke on reset</p>
              <p className="mt-1 text-[11px] text-slate-500">Active refresh tokens are revoked after a successful reset.</p>
            </article>
          </div>
        </section>

        <div className="lg:col-span-5">
          <section className="w-full space-y-6 rounded-3xl border border-slate-200/90 bg-white p-6 shadow-xl shadow-slate-200/50 sm:p-8">
            {step === 'contact' && (
              <>
                <div className="space-y-1.5">
                  <h2 className="text-2xl font-bold tracking-tight text-slate-900">Reset your password</h2>
                  <p className="text-sm text-slate-500">
                    Enter a registered email or mobile number to receive a 6-digit code.
                  </p>
                </div>

                <form className="space-y-4" onSubmit={onSendLink}>
                  <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                    Email address or mobile number
                    <input
                      value={contact}
                      onChange={(event) => setContact(event.target.value)}
                      placeholder="scholar@campus.edu.np or 98xxxxxxxx"
                      className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900 outline-none"
                    />
                  </label>
                  {notice && <p className="text-sm font-medium text-rose-600">{notice}</p>}
                  <button
                    type="submit"
                    disabled={sendCode.isPending}
                    className="w-full rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white disabled:opacity-60"
                  >
                    {sendCode.isPending ? 'Sending...' : 'Send Reset Link →'}
                  </button>
                </form>
              </>
            )}

            {step === 'otp' && (
              <>
                <div className="space-y-1.5">
                  <h2 className="text-2xl font-bold tracking-tight text-slate-900">Enter verification code</h2>
                  <p className="text-sm text-slate-500">
                    Code for {contact.trim()}. In local development, copy it from the API log.
                  </p>
                </div>
                {info && <p className="text-sm font-medium text-brand-700">{info}</p>}

                <form className="space-y-4" onSubmit={onVerifyCode}>
                  <div className="flex gap-2">
                    {otp.map((digit, index) => (
                      <input
                        key={index}
                        value={digit}
                        onChange={(event) => updateOtp(index, event.target.value)}
                        maxLength={1}
                        inputMode="numeric"
                        className="h-11 w-10 rounded-xl border border-slate-200 bg-white text-center font-sans text-sm font-bold text-slate-900 outline-none"
                      />
                    ))}
                  </div>
                  <div className="flex items-center justify-between gap-3">
                    <p
                      className={`text-sm font-semibold ${
                        timer > 0 ? 'text-brand-700' : 'text-rose-600'
                      }`}
                    >
                      {timer > 0 ? `Code timer ${formatTimer(timer)}` : 'Code timer expired'}
                    </p>
                    <button
                      type="button"
                      disabled={timer > 0 || resendCode.isPending}
                      onClick={onResendOtp}
                      className="cursor-pointer text-sm font-semibold text-brand-600 disabled:cursor-not-allowed disabled:text-slate-400"
                    >
                      {resendCode.isPending ? 'Sending...' : 'Resend OTP'}
                    </button>
                  </div>
                  {notice && <p className="text-sm font-medium text-rose-600">{notice}</p>}
                  <button
                    type="submit"
                    disabled={verifyCode.isPending}
                    className="w-full rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white disabled:opacity-60"
                  >
                    {verifyCode.isPending ? 'Verifying...' : 'Verify code →'}
                  </button>
                </form>

              </>
            )}

            {step === 'reset' && (
              <>
                <div className="space-y-1.5">
                  <h2 className="text-2xl font-bold tracking-tight text-slate-900">Create a new password</h2>
                  <p className="text-sm text-slate-500">Choose a new password for {contact.trim()}.</p>
                </div>

                <form className="space-y-4" onSubmit={onResetPassword}>
                  <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                    New password
                    <input
                      type="password"
                      value={password}
                      onChange={(event) => setPassword(event.target.value)}
                      className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900 outline-none"
                    />
                  </label>
                  <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                    Confirm new password
                    <input
                      type="password"
                      value={confirmPassword}
                      onChange={(event) => setConfirmPassword(event.target.value)}
                      className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900 outline-none"
                    />
                  </label>
                  <p className="text-[11px] font-medium text-slate-500">Use at least 8 characters.</p>
                  {notice && <p className="text-sm font-medium text-rose-600">{notice}</p>}
                  <button
                    type="submit"
                    disabled={updatePassword.isPending}
                    className="w-full rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white disabled:opacity-60"
                  >
                    {updatePassword.isPending ? 'Updating...' : 'Update password →'}
                  </button>
                </form>
              </>
            )}

            {step === 'done' && (
              <div className="space-y-4">
                <div className="space-y-1.5">
                  <h2 className="text-2xl font-bold tracking-tight text-slate-900">Password updated</h2>
                  <p className="text-sm text-slate-500">
                    Sign in again with your new password for {contact.trim()}.
                  </p>
                </div>
                <button
                  type="button"
                  onClick={() => navigate('/login')}
                  className="inline-flex w-full cursor-pointer items-center justify-center rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white"
                >
                  Back to Sign In
                </button>
              </div>
            )}

            {step !== 'done' && (
              <div className="flex items-center justify-between gap-3 border-t border-slate-100 pt-4">
                {step === 'otp' ? (
                  <button
                    type="button"
                    onClick={() => {
                      setNotice('')
                      setInfo('')
                      setOtp(['', '', '', '', '', ''])
                      setTimer(0)
                      setStep('contact')
                    }}
                    className="cursor-pointer text-sm font-medium text-slate-500 hover:text-brand-700"
                  >
                    Change email or phone
                  </button>
                ) : (
                  <span />
                )}
                <Link
                  to="/login"
                  className="text-sm font-semibold text-brand-700 hover:text-brand-600"
                >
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
