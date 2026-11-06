import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { RecoveryLayout } from '../components/RecoveryLayout'
import { readApiError, resendResetCode, verifyResetCode } from '../../../services/authService'

const OTP_SECONDS = 5 * 60

function formatTimer(totalSeconds: number) {
  const minutes = Math.floor(totalSeconds / 60)
  const seconds = totalSeconds % 60
  return `${minutes}:${seconds.toString().padStart(2, '0')}`
}

export function VerifyOtpPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const email = (location.state as { email?: string } | null)?.email?.trim() ?? ''
  const [otp, setOtp] = useState(['', '', '', '', '', ''])
  const [notice, setNotice] = useState('')
  const [info, setInfo] = useState('If an account exists for that email, a reset code was sent.')
  const [expiresIn, setExpiresIn] = useState(OTP_SECONDS)
  const inputs = useRef<Array<HTMLInputElement | null>>([])

  useEffect(() => {
    if (expiresIn <= 0) return
    const id = window.setTimeout(() => {
      setExpiresIn((current) => (current > 0 ? current - 1 : 0))
    }, 1000)
    return () => window.clearTimeout(id)
  }, [expiresIn])

  const verifyCode = useMutation({
    mutationFn: () => verifyResetCode(email, otp.join('')),
    onSuccess: (resetToken) => {
      navigate('/forgot-password/reset', { state: { email, resetToken } })
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  const resendCode = useMutation({
    mutationFn: () => resendResetCode(email),
    onSuccess: (message) => {
      setNotice('')
      setInfo(message || 'If an account exists for that email, a reset code was sent.')
      setOtp(['', '', '', '', '', ''])
      setExpiresIn(OTP_SECONDS)
      inputs.current[0]?.focus()
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  if (!email) return <Navigate to="/forgot-password" replace />

  function updateOtp(index: number, value: string) {
    const digits = value.replace(/\D/g, '')
    if (!digits) {
      setOtp((current) => current.map((item, i) => (i === index ? '' : item)))
      return
    }
    setOtp((current) => {
      const next = [...current]
      digits.split('').forEach((digit, offset) => {
        if (index + offset < next.length) next[index + offset] = digit
      })
      return next
    })
    const focusIndex = Math.min(index + digits.length, 5)
    inputs.current[focusIndex]?.focus()
  }

  function onVerify(event: FormEvent) {
    event.preventDefault()
    if (expiresIn <= 0) {
      setNotice('That code has expired. Request a new one.')
      return
    }
    if (otp.some((digit) => !digit)) {
      setNotice('Enter the full 6-digit code.')
      return
    }
    setNotice('')
    verifyCode.mutate()
  }

  return (
    <RecoveryLayout>
      <div className="space-y-1.5">
        <h2 className="text-2xl font-bold tracking-tight text-slate-900">Enter verification code</h2>
        <p className="text-sm text-slate-500">We sent a 6-digit code to {email}.</p>
      </div>
      {info && <p className="text-sm font-medium text-brand-700">{info}</p>}
      <form className="space-y-4" onSubmit={onVerify}>
        <div className="flex gap-2">
          {otp.map((digit, index) => (
            <input
              key={index}
              ref={(element) => {
                inputs.current[index] = element
              }}
              value={digit}
              onChange={(event) => updateOtp(index, event.target.value)}
              maxLength={index === 0 ? 6 : 1}
              inputMode="numeric"
              autoComplete={index === 0 ? 'one-time-code' : 'off'}
              aria-label={`Digit ${index + 1}`}
              className="h-11 w-10 rounded-xl border border-slate-200 bg-white text-center font-sans text-sm font-bold text-slate-900 outline-none"
            />
          ))}
        </div>
        <div className="flex items-center justify-between gap-3">
          <p className={`text-sm font-semibold ${expiresIn > 0 ? 'text-brand-700' : 'text-rose-600'}`}>
            {expiresIn > 0 ? `Code expires in ${formatTimer(expiresIn)}` : 'Code expired'}
          </p>
          <button
            type="button"
            disabled={resendCode.isPending}
            onClick={() => resendCode.mutate()}
            className="cursor-pointer text-sm font-semibold text-brand-600 disabled:cursor-not-allowed disabled:text-slate-400"
          >
            {resendCode.isPending ? 'Sending...' : 'Resend OTP'}
          </button>
        </div>
        {notice && <p className="text-sm font-medium text-rose-600">{notice}</p>}
        <button
          type="submit"
          disabled={verifyCode.isPending || expiresIn <= 0}
          className="w-full cursor-pointer rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white disabled:cursor-not-allowed disabled:opacity-60"
        >
          {verifyCode.isPending ? 'Verifying...' : 'Verify OTP'}
        </button>
      </form>
      <Link to="/forgot-password" className="text-sm font-medium text-slate-500 hover:text-brand-700">
        Use a different email
      </Link>
    </RecoveryLayout>
  )
}
