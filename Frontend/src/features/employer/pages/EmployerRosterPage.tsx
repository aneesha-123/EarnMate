import { Component, lazy, Suspense, useEffect, useMemo, useState, type ErrorInfo, type ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toDataURL } from 'qrcode'
import { readApiError } from '../../../services/authService'
import {
  generateCandidateQr,
  getCandidateQr,
  regenerateCandidateQr,
} from '../../../services/candidateService'
import {
  correctCheckout,
  createEmployerTransfer,
  getWeeklyRoster,
  scanStudentQr,
  type EmployerRosterStudent,
} from '../../../services/rosterService'
import { formatShiftWhen as formatShiftWhenWall } from '../../../utils/shiftSchedule'
import {
  createEmployerPayoutIdempotencyKey,
  formatRosterPayAmount,
  isPaidTransferStatus,
} from '../employerPayoutUi'
import axios from 'axios'

const StudentQrScanner = lazy(() => import('../components/StudentQrScanner'))

class ScannerErrorBoundary extends Component<
  { children: ReactNode; onClose: () => void },
  { failed: boolean }
> {
  state = { failed: false }

  static getDerivedStateFromError() {
    return { failed: true }
  }

  componentDidCatch(_error: Error, _info: ErrorInfo) {
    /* keep roster page alive if the camera module throws */
  }

  render() {
    if (this.state.failed) {
      return (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 px-4">
          <div className="w-full max-w-md rounded-3xl bg-white p-5 text-center shadow-xl">
            <p className="text-sm font-semibold text-rose-600">
              Camera scanner could not be opened. Allow camera access and try again.
            </p>
            <button
              type="button"
              onClick={this.props.onClose}
              className="mt-4 cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white"
            >
              Close
            </button>
          </div>
        </div>
      )
    }
    return this.props.children
  }
}

function startOfWeek(value: Date) {
  const day = new Date(Date.UTC(value.getUTCFullYear(), value.getUTCMonth(), value.getUTCDate()))
  const offset = (day.getUTCDay() + 6) % 7
  day.setUTCDate(day.getUTCDate() - offset)
  day.setUTCHours(0, 0, 0, 0)
  return day
}

function addDays(value: Date, days: number) {
  const next = new Date(value)
  next.setUTCDate(next.getUTCDate() + days)
  return next
}

function toIsoDate(value: Date) {
  return value.toISOString()
}

function formatWeekRange(weekStart: string, weekEnd: string) {
  const start = new Date(weekStart)
  const end = addDays(new Date(weekEnd), -1)
  const opts: Intl.DateTimeFormatOptions = { day: 'numeric', month: 'short', year: 'numeric' }
  return `${start.toLocaleDateString('en-IN', opts)} – ${end.toLocaleDateString('en-IN', opts)}`
}

function formatShiftWhen(value: string) {
  return formatShiftWhenWall(value)
}

function formatClock(value: string | null) {
  if (!value) return '—'
  return new Date(value).toLocaleTimeString('en-IN', { hour: 'numeric', minute: '2-digit' })
}

function initials(name: string) {
  return (
    name
      .split(' ')
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0]?.toUpperCase())
      .join('') || 'ST'
  )
}

function attendanceTone(status: string) {
  if (status === 'Checked Out') return 'bg-sky-50 text-sky-700'
  if (status === 'Checked In') return 'bg-emerald-50 text-emerald-700'
  return 'bg-slate-100 text-slate-500'
}

export function EmployerRosterPage() {
  const queryClient = useQueryClient()
  const [weekStart, setWeekStart] = useState(() => startOfWeek(new Date()))
  const [qrOpenId, setQrOpenId] = useState<number | null>(null)
  const [qrImage, setQrImage] = useState('')
  const [qrError, setQrError] = useState('')
  const [qrMessage, setQrMessage] = useState('')
  const [scannerOpen, setScannerOpen] = useState(false)
  const [scannerKey, setScannerKey] = useState(0)
  const [scanNotice, setScanNotice] = useState('')
  const [scanError, setScanError] = useState('')
  const [expandedShiftIds, setExpandedShiftIds] = useState<number[]>([])
  const [expandedInitialized, setExpandedInitialized] = useState(false)
  const [payConfirm, setPayConfirm] = useState<{
    student: EmployerRosterStudent
    shiftTitle: string
  } | null>(null)
  const [payNotice, setPayNotice] = useState('')
  const [payError, setPayError] = useState('')

  const weekKey = toIsoDate(weekStart)
  const rosterQuery = useQuery({
    queryKey: ['employer-roster', weekKey],
    queryFn: () => getWeeklyRoster(weekKey),
  })

  const qrQuery = useQuery({
    queryKey: ['candidate-qr', qrOpenId],
    queryFn: () => getCandidateQr(qrOpenId as number),
    enabled: qrOpenId != null,
  })

  const generateQr = useMutation({
    mutationFn: (applicationId: number) => generateCandidateQr(applicationId),
    onSuccess: (result, applicationId) => {
      setQrError('')
      setQrMessage(result.created ? 'QR code generated.' : 'QR code is ready.')
      queryClient.setQueryData(['candidate-qr', applicationId], result)
      void queryClient.invalidateQueries({ queryKey: ['employer-roster'] })
    },
    onError: (error) => {
      setQrMessage('')
      setQrError(readApiError(error) || 'QR code could not be generated.')
    },
  })

  const regenerateQr = useMutation({
    mutationFn: (applicationId: number) => regenerateCandidateQr(applicationId),
    onSuccess: (result, applicationId) => {
      setQrError('')
      setQrMessage('QR code regenerated. The previous code no longer works.')
      setQrOpenId(applicationId)
      queryClient.setQueryData(['candidate-qr', applicationId], result)
      void queryClient.invalidateQueries({ queryKey: ['employer-roster'] })
    },
    onError: (error) => {
      setQrMessage('')
      setQrError(readApiError(error) || 'QR code could not be regenerated.')
    },
  })

  const scanQr = useMutation({
    mutationFn: (token: string) => scanStudentQr(token),
    onSuccess: (response) => {
      setScanError('')
      const hours =
        response.result.action === 'CheckOut' && response.result.workedHoursLabel
          ? ` Worked ${response.result.workedHoursLabel}.`
          : ''
      setScanNotice((response.message || 'Attendance updated successfully.') + hours)
      setScannerOpen(false)
      return queryClient.invalidateQueries({ queryKey: ['employer-roster'] })
    },
    onError: (error) => {
      setScanNotice('')
      setScanError(readApiError(error) || 'Attendance scan failed.')
      setScannerOpen(false)
    },
  })

  const approveCheckout = useMutation({
    mutationFn: (applicationId: number) => correctCheckout(applicationId),
    onSuccess: (response) => {
      setScanError('')
      setScanNotice(
        `${response.message} ${response.result.studentName} worked ${response.result.workedHoursLabel}.`,
      )
      return queryClient.invalidateQueries({ queryKey: ['employer-roster'] })
    },
    onError: (error) => {
      setScanNotice('')
      setScanError(readApiError(error) || 'Check-out could not be approved.')
    },
  })

  const payStudent = useMutation({
    mutationFn: async (student: EmployerRosterStudent) => {
      if (student.paymentId == null) {
        throw new Error('No allocated payment for this student.')
      }
      const key = createEmployerPayoutIdempotencyKey(student.paymentId)
      return createEmployerTransfer(student.paymentId, key)
    },
    onSuccess: (response) => {
      setPayError('')
      const status = response.transfer.transferStatus
      const paid = isPaidTransferStatus(status)
      setPayNotice(
        paid
          ? `Transfer succeeded for ${formatRosterPayAmount(response.transfer.amount, response.transfer.currency)}. Settlement remains separate.`
          : `${response.message} Status: ${status}. Settlement: ${response.transfer.settlementStatus}.`,
      )
      setPayConfirm(null)
      return queryClient.invalidateQueries({ queryKey: ['employer-roster'] })
    },
    onError: (error) => {
      setPayNotice('')
      let message = readApiError(error) || 'Payout could not be started.'
      if (axios.isAxiosError(error)) {
        const status = error.response?.status
        if (status === 503) {
          message =
            readApiError(error) ||
            'Transfers are currently unavailable (feature disabled or provider not configured).'
        } else if (status === 409) {
          message = readApiError(error) || 'Transfer conflict. Refresh and try again.'
        } else if (status === 403 || status === 401) {
          message = readApiError(error) || 'You are not authorized for this payout.'
        } else if (status === 404) {
          message = readApiError(error) || 'Payment was not found for this employer.'
        }
      }
      setPayError(message)
      setPayConfirm(null)
    },
  })

  useEffect(() => {
    const token = qrQuery.data?.token
    if (qrOpenId == null || !qrQuery.data?.generated || !token) {
      setQrImage('')
      return
    }
    let cancelled = false
    toDataURL(token, { width: 180, margin: 1 })
      .then((url) => {
        if (!cancelled) setQrImage(url)
      })
      .catch(() => {
        if (!cancelled) setQrError('QR code could not be drawn.')
      })
    return () => {
      cancelled = true
    }
  }, [qrOpenId, qrQuery.data?.generated, qrQuery.data?.token])

  useEffect(() => {
    if (qrQuery.isError) {
      setQrError(readApiError(qrQuery.error) || 'QR code could not be loaded.')
    }
  }, [qrQuery.isError, qrQuery.error])

  const shifts = rosterQuery.data?.shifts ?? []
  const hiredCount = useMemo(
    () => shifts.reduce((total, shift) => total + shift.students.length, 0),
    [shifts],
  )
  const weekLabel = rosterQuery.data
    ? formatWeekRange(rosterQuery.data.weekStart, rosterQuery.data.weekEnd)
    : formatWeekRange(weekKey, toIsoDate(addDays(weekStart, 7)))

  useEffect(() => {
    setExpandedInitialized(false)
    setExpandedShiftIds([])
  }, [weekKey])

  useEffect(() => {
    if (!rosterQuery.isSuccess || expandedInitialized) return
    const firstWithStudents = shifts.find((shift) => shift.students.length > 0)
    setExpandedShiftIds(firstWithStudents ? [firstWithStudents.shiftId] : [])
    setExpandedInitialized(true)
  }, [rosterQuery.isSuccess, shifts, expandedInitialized])

  function moveWeek(days: number) {
    setWeekStart((current) => addDays(current, days))
    setQrOpenId(null)
    setQrError('')
    setQrMessage('')
    setQrImage('')
    setScanNotice('')
    setScanError('')
    setExpandedInitialized(false)
    setExpandedShiftIds([])
  }

  function toggleShift(shiftId: number) {
    setExpandedShiftIds((current) =>
      current.includes(shiftId) ? current.filter((id) => id !== shiftId) : [...current, shiftId],
    )
  }

  function openScanner() {
    setScanNotice('')
    setScanError('')
    setScannerKey((current) => current + 1)
    setScannerOpen(true)
  }

  function closeScanner() {
    if (scanQr.isPending) return
    setScannerOpen(false)
  }

  function openQr(student: EmployerRosterStudent) {
    setQrError('')
    setQrMessage('')
    setQrImage('')
    setQrOpenId(student.applicationId)
    if (!student.hasQr) {
      generateQr.mutate(student.applicationId)
    }
  }

  function closeQr() {
    setQrOpenId(null)
    setQrError('')
    setQrMessage('')
    setQrImage('')
  }

  const openStudent = shifts.flatMap((shift) => shift.students).find((row) => row.applicationId === qrOpenId)
  const currentWeekStart = startOfWeek(new Date()).getTime()
  const viewingWeekStart = weekStart.getTime()
  const isCurrentWeek = viewingWeekStart === currentWeekStart
  const isPastWeek = viewingWeekStart < currentWeekStart
  const isFutureWeek = viewingWeekStart > currentWeekStart
  const weekNavIdle = 'cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-bold text-slate-600'
  const weekNavActive =
    'cursor-pointer rounded-xl border border-brand-200 bg-brand-50 px-3 py-2 text-sm font-bold text-brand-700'

  return (
    <main className="mx-auto max-w-[1440px] px-4 py-5 lg:px-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-extrabold tracking-tight">Weekly Roster</h1>
          <p className="mt-2 text-sm font-medium text-slate-500">
            Track hired students by shift, then expand a shift to review attendance.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={openScanner}
            className="cursor-pointer rounded-xl border border-brand-600 bg-brand-600 px-3 py-2 text-sm font-bold text-white"
          >
            Scan Student QR
          </button>
          <button
            type="button"
            onClick={() => moveWeek(-7)}
            className={isPastWeek ? weekNavActive : weekNavIdle}
          >
            Previous
          </button>
          <button
            type="button"
            onClick={() => {
              setWeekStart(startOfWeek(new Date()))
              closeQr()
              setScanNotice('')
              setScanError('')
              setExpandedInitialized(false)
              setExpandedShiftIds([])
            }}
            className={isCurrentWeek ? weekNavActive : weekNavIdle}
          >
            This week
          </button>
          <button
            type="button"
            onClick={() => moveWeek(7)}
            className={isFutureWeek ? weekNavActive : weekNavIdle}
          >
            Next
          </button>
        </div>
      </div>

      <div className="mt-4 flex flex-wrap items-center gap-3">
        <p className="rounded-full bg-brand-50 px-3 py-1 text-xs font-bold text-brand-700">{weekLabel}</p>
        {rosterQuery.isSuccess && (
          <p className="text-xs font-semibold text-slate-500">
            {shifts.length} shift{shifts.length === 1 ? '' : 's'} · {hiredCount} hired student
            {hiredCount === 1 ? '' : 's'}
          </p>
        )}
      </div>

      {scanNotice && (
        <p className="mt-4 rounded-xl bg-emerald-50 px-4 py-3 text-sm font-semibold text-emerald-700">{scanNotice}</p>
      )}
      {scanError && (
        <p className="mt-4 rounded-xl bg-rose-50 px-4 py-3 text-sm font-semibold text-rose-600">{scanError}</p>
      )}
      {payNotice && (
        <p className="mt-4 rounded-xl bg-emerald-50 px-4 py-3 text-sm font-semibold text-emerald-700">{payNotice}</p>
      )}
      {payError && (
        <p className="mt-4 rounded-xl bg-rose-50 px-4 py-3 text-sm font-semibold text-rose-600">{payError}</p>
      )}

      {scannerOpen && (
        <ScannerErrorBoundary key={scannerKey} onClose={closeScanner}>
          <Suspense
            fallback={
              <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 px-4">
                <p className="rounded-2xl bg-white px-5 py-4 text-sm font-semibold text-slate-600">
                  Opening camera scanner…
                </p>
              </div>
            }
          >
            <StudentQrScanner
              busy={scanQr.isPending}
              onScan={(token) => scanQr.mutate(token)}
              onClose={closeScanner}
            />
          </Suspense>
        </ScannerErrorBoundary>
      )}

      <section className="mt-5">
        <div className="mb-3 flex flex-wrap items-end justify-between gap-2">
          <div>
            <h2 className="text-lg font-extrabold text-slate-900">Shift attendance</h2>
            <p className="mt-1 text-xs font-semibold text-slate-500">
              Expand a shift to review each hired student’s check-in, check-out, and working hours.
            </p>
          </div>
          {rosterQuery.isFetching && rosterQuery.isSuccess && (
            <p className="text-xs font-semibold text-brand-700">Refreshing attendance…</p>
          )}
        </div>

        <div className="space-y-4">
          {(rosterQuery.isPending || rosterQuery.isFetching) && !rosterQuery.isSuccess && (
            <p className="rounded-2xl border border-slate-200 bg-white p-6 text-sm font-semibold text-slate-500">
              Loading weekly attendance…
            </p>
          )}
          {rosterQuery.isError && (
            <p className="rounded-2xl border border-rose-200 bg-white p-6 text-sm font-semibold text-rose-600">
              {readApiError(rosterQuery.error) || 'Weekly roster could not be loaded.'}
            </p>
          )}
          {rosterQuery.isSuccess && shifts.length === 0 && (
            <div className="rounded-2xl border border-dashed border-brand-200 bg-white px-6 py-12 text-center">
              <p className="text-lg font-extrabold text-slate-800">No shifts with hired students this week</p>
              <p className="mt-2 text-sm font-medium text-slate-500">
                Confirm a hire from Candidates after the student accepts the offer. Hired students will appear
                here for attendance.
              </p>
            </div>
          )}

          {shifts.map((shift) => {
            const expanded = expandedShiftIds.includes(shift.shiftId)
            return (
              <article
                key={shift.shiftId}
                className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm"
              >
                <button
                  type="button"
                  onClick={() => toggleShift(shift.shiftId)}
                  className="flex w-full cursor-pointer flex-wrap items-start justify-between gap-3 border-b border-brand-50 bg-brand-50/70 px-4 py-3 text-left"
                  aria-expanded={expanded}
                >
                  <div className="min-w-0">
                    <div className="flex items-center gap-2">
                      <span className="text-sm font-extrabold text-brand-700" aria-hidden>
                        {expanded ? '▾' : '▸'}
                      </span>
                      <h3 className="text-base font-extrabold text-brand-700">{shift.title}</h3>
                    </div>
                    <p className="mt-1 pl-5 text-xs font-semibold text-slate-500">
                      {formatShiftWhen(shift.startsAt)} – {formatShiftWhen(shift.endsAt)}
                    </p>
                  </div>
                </button>

                {expanded && (
                  <>
                    {shift.students.length === 0 ? (
                      <p className="px-4 py-6 text-sm font-semibold text-slate-500">
                        No hired students on this shift yet.
                      </p>
                    ) : (
                      <>
                        <div className="hidden overflow-x-auto md:block">
                          <table className="min-w-full text-left text-sm">
                            <thead className="bg-slate-50 text-[11px] font-bold uppercase tracking-wide text-slate-500">
                              <tr>
                                <th className="px-4 py-3">Student</th>
                                <th className="px-4 py-3">Check-in</th>
                                <th className="px-4 py-3">Check-out</th>
                                <th className="px-4 py-3">Working Hours</th>
                                <th className="px-4 py-3">Status</th>
                                <th className="px-4 py-3">Pay Amount</th>
                                <th className="px-4 py-3">Action</th>
                              </tr>
                            </thead>
                            <tbody>
                              {shift.students.map((student) => (
                                <tr
                                  key={student.applicationId}
                                  className="border-t border-slate-100 align-middle"
                                >
                                  <td className="px-4 py-3">
                                    <div className="flex items-center gap-3">
                                      <StudentAvatar student={student} />
                                      <span className="font-bold text-slate-900">{student.fullName}</span>
                                    </div>
                                  </td>
                                  <td className="px-4 py-3 font-semibold text-slate-600">
                                    {formatClock(student.checkedInAt)}
                                  </td>
                                  <td className="px-4 py-3 font-semibold text-slate-600">
                                    {formatClock(student.checkedOutAt)}
                                  </td>
                                  <td className="px-4 py-3 font-semibold text-slate-700">
                                    {student.workedHoursLabel ?? '—'}
                                  </td>
                                  <td className="px-4 py-3">
                                    <span
                                      className={`rounded-full px-2.5 py-1 text-[11px] font-bold ${attendanceTone(student.attendanceStatus)}`}
                                    >
                                      {student.attendanceStatus}
                                    </span>
                                  </td>
                                  <td className="px-4 py-3">
                                    <PayAmountCell
                                      student={student}
                                      paying={
                                        payStudent.isPending &&
                                        payConfirm?.student.applicationId === student.applicationId
                                      }
                                      onPay={() => {
                                        setPayError('')
                                        setPayNotice('')
                                        setPayConfirm({ student, shiftTitle: shift.title })
                                      }}
                                    />
                                  </td>
                                  <td className="px-4 py-3">
                                    <StudentActions
                                      student={student}
                                      qrOpenId={qrOpenId}
                                      generatePending={generateQr.isPending}
                                      regeneratePending={regenerateQr.isPending}
                                      approvePending={approveCheckout.isPending}
                                      qrLoading={qrQuery.isPending}
                                      onToggleQr={() =>
                                        qrOpenId === student.applicationId ? closeQr() : openQr(student)
                                      }
                                      onRegenerate={() => regenerateQr.mutate(student.applicationId)}
                                      onApprove={() => approveCheckout.mutate(student.applicationId)}
                                      regenerateBusy={
                                        regenerateQr.isPending &&
                                        regenerateQr.variables === student.applicationId
                                      }
                                      approveBusy={
                                        approveCheckout.isPending &&
                                        approveCheckout.variables === student.applicationId
                                      }
                                    />
                                  </td>
                                </tr>
                              ))}
                            </tbody>
                          </table>
                        </div>

                        <div className="space-y-3 p-4 md:hidden">
                          {shift.students.map((student) => (
                            <div
                              key={student.applicationId}
                              className="rounded-xl border border-slate-200 bg-slate-50/60 p-3"
                            >
                              <div className="flex items-start justify-between gap-3">
                                <div className="flex items-center gap-3">
                                  <StudentAvatar student={student} />
                                  <p className="text-sm font-extrabold text-slate-900">{student.fullName}</p>
                                </div>
                                <span
                                  className={`rounded-full px-2.5 py-1 text-[11px] font-bold ${attendanceTone(student.attendanceStatus)}`}
                                >
                                  {student.attendanceStatus}
                                </span>
                              </div>
                              <dl className="mt-3 grid grid-cols-2 gap-2 text-xs">
                                <div>
                                  <dt className="font-bold uppercase tracking-wide text-slate-400">Check-in</dt>
                                  <dd className="mt-0.5 font-semibold text-slate-700">
                                    {formatClock(student.checkedInAt)}
                                  </dd>
                                </div>
                                <div>
                                  <dt className="font-bold uppercase tracking-wide text-slate-400">Check-out</dt>
                                  <dd className="mt-0.5 font-semibold text-slate-700">
                                    {formatClock(student.checkedOutAt)}
                                  </dd>
                                </div>
                                <div className="col-span-2">
                                  <dt className="font-bold uppercase tracking-wide text-slate-400">
                                    Working Hours
                                  </dt>
                                  <dd className="mt-0.5 font-semibold text-slate-700">
                                    {student.workedHoursLabel ?? '—'}
                                  </dd>
                                </div>
                                <div className="col-span-2">
                                  <dt className="font-bold uppercase tracking-wide text-slate-400">
                                    Pay Amount
                                  </dt>
                                  <dd className="mt-1">
                                    <PayAmountCell
                                      student={student}
                                      paying={
                                        payStudent.isPending &&
                                        payConfirm?.student.applicationId === student.applicationId
                                      }
                                      onPay={() => {
                                        setPayError('')
                                        setPayNotice('')
                                        setPayConfirm({ student, shiftTitle: shift.title })
                                      }}
                                      stacked
                                    />
                                  </dd>
                                </div>
                              </dl>
                              <div className="mt-3">
                                <StudentActions
                                  student={student}
                                  qrOpenId={qrOpenId}
                                  generatePending={generateQr.isPending}
                                  regeneratePending={regenerateQr.isPending}
                                  approvePending={approveCheckout.isPending}
                                  qrLoading={qrQuery.isPending}
                                  onToggleQr={() =>
                                    qrOpenId === student.applicationId ? closeQr() : openQr(student)
                                  }
                                  onRegenerate={() => regenerateQr.mutate(student.applicationId)}
                                  onApprove={() => approveCheckout.mutate(student.applicationId)}
                                  regenerateBusy={
                                    regenerateQr.isPending &&
                                    regenerateQr.variables === student.applicationId
                                  }
                                  approveBusy={
                                    approveCheckout.isPending &&
                                    approveCheckout.variables === student.applicationId
                                  }
                                  stacked
                                />
                              </div>
                            </div>
                          ))}
                        </div>
                      </>
                    )}

                    {qrOpenId != null &&
                      shift.students.some((student) => student.applicationId === qrOpenId) && (
                        <div className="border-t border-slate-100 bg-brand-50/50 px-4 py-4 text-center">
                          {qrError && <p className="text-xs font-semibold text-rose-600">{qrError}</p>}
                          {qrMessage && (
                            <p className="mb-2 text-xs font-semibold text-brand-700">{qrMessage}</p>
                          )}
                          {(generateQr.isPending || regenerateQr.isPending || qrQuery.isPending) &&
                            !qrError && (
                              <p className="text-xs font-semibold text-slate-500">Loading QR code.</p>
                            )}
                          {!generateQr.isPending &&
                            !regenerateQr.isPending &&
                            !qrQuery.isPending &&
                            !qrError &&
                            qrQuery.data?.generated && (
                              <>
                                {qrImage ? (
                                  <img src={qrImage} alt="" className="mx-auto h-40 w-40" />
                                ) : (
                                  <p className="text-xs font-semibold text-slate-500">Preparing QR code.</p>
                                )}
                                <p className="mt-2 text-sm font-extrabold text-slate-900">
                                  {qrQuery.data.studentName || openStudent?.fullName}
                                </p>
                                <p className="text-xs font-semibold text-slate-500">
                                  {qrQuery.data.shiftTitle || openStudent?.shiftTitle || shift.title}
                                </p>
                              </>
                            )}
                          {!generateQr.isPending &&
                            !qrQuery.isPending &&
                            !qrError &&
                            qrQuery.data &&
                            !qrQuery.data.generated && (
                              <p className="text-xs font-semibold text-slate-600">QR code is not ready yet.</p>
                            )}
                        </div>
                      )}
                  </>
                )}
              </article>
            )
          })}
        </div>
      </section>

      {payConfirm && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/55 px-4">
          <div className="w-full max-w-md rounded-3xl border border-brand-100 bg-white p-5 shadow-xl">
            <h2 className="text-lg font-extrabold text-slate-900">Confirm student payout</h2>
            <p className="mt-2 text-sm font-medium text-slate-600">
              This starts a transfer request. Status is confirmed by the server — this dialog will not
              mark the student as paid by itself.
            </p>
            <dl className="mt-4 space-y-2 text-sm">
              <div className="flex justify-between gap-3">
                <dt className="font-semibold text-slate-500">Student</dt>
                <dd className="font-bold text-slate-900">{payConfirm.student.fullName}</dd>
              </div>
              <div className="flex justify-between gap-3">
                <dt className="font-semibold text-slate-500">Shift</dt>
                <dd className="font-bold text-slate-900">{payConfirm.shiftTitle}</dd>
              </div>
              <div className="flex justify-between gap-3">
                <dt className="font-semibold text-slate-500">Amount</dt>
                <dd className="font-extrabold text-brand-700">
                  {formatRosterPayAmount(
                    payConfirm.student.payableAmount,
                    payConfirm.student.currency,
                  )}
                </dd>
              </div>
            </dl>
            {!payConfirm.student.transfersFeatureEnabled && (
              <p className="mt-3 text-xs font-semibold text-amber-800">
                Transfers are currently unavailable on the server. The request will be rejected until
                Transfers:Enabled is configured.
              </p>
            )}
            <div className="mt-5 flex flex-wrap justify-end gap-2">
              <button
                type="button"
                disabled={payStudent.isPending}
                onClick={() => setPayConfirm(null)}
                className="cursor-pointer rounded-xl border border-slate-200 px-4 py-2 text-sm font-bold text-slate-600 disabled:opacity-60"
              >
                Cancel
              </button>
              <button
                type="button"
                disabled={payStudent.isPending || !payConfirm.student.payButtonEnabled}
                onClick={() => payStudent.mutate(payConfirm.student)}
                className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
              >
                {payStudent.isPending ? 'Submitting…' : 'Confirm transfer'}
              </button>
            </div>
          </div>
        </div>
      )}
    </main>
  )
}

function PayAmountCell({
  student,
  onPay,
  paying,
  stacked = false,
}: {
  student: EmployerRosterStudent
  onPay: () => void
  paying: boolean
  stacked?: boolean
}) {
  return (
    <div className={stacked ? 'space-y-2' : 'min-w-[9rem] space-y-1'}>
      <p className="font-extrabold text-slate-900">
        {formatRosterPayAmount(student.payableAmount, student.currency)}
      </p>
      <p className="text-[11px] font-semibold text-slate-500">{student.payoutStatusLabel}</p>
      {student.latestSettlementStatus && student.latestTransferStatus === 'Succeeded' && (
        <p className="text-[10px] font-medium text-slate-400">
          Settlement: {student.latestSettlementStatus}
        </p>
      )}
      <button
        type="button"
        disabled={!student.payButtonEnabled || paying}
        title={student.payDisabledReason ?? undefined}
        onClick={onPay}
        className={`${stacked ? 'w-full' : ''} cursor-pointer rounded-xl border border-brand-600 bg-brand-600 px-3 py-1.5 text-xs font-bold text-white disabled:cursor-not-allowed disabled:border-slate-200 disabled:bg-slate-100 disabled:text-slate-400`}
      >
        {paying ? 'Paying…' : 'Pay'}
      </button>
    </div>
  )
}

function StudentActions({
  student,
  qrOpenId,
  generatePending,
  regeneratePending,
  approvePending,
  qrLoading,
  onToggleQr,
  onRegenerate,
  onApprove,
  regenerateBusy,
  approveBusy,
  stacked = false,
}: {
  student: EmployerRosterStudent
  qrOpenId: number | null
  generatePending: boolean
  regeneratePending: boolean
  approvePending: boolean
  qrLoading: boolean
  onToggleQr: () => void
  onRegenerate: () => void
  onApprove: () => void
  regenerateBusy: boolean
  approveBusy: boolean
  stacked?: boolean
}) {
  const open = qrOpenId === student.applicationId
  return (
    <div className={`flex flex-wrap gap-2 ${stacked ? '' : ''}`}>
      <button
        type="button"
        disabled={(generatePending || regeneratePending) && open}
        onClick={onToggleQr}
        className={`${stacked ? 'flex-1' : ''} cursor-pointer rounded-xl border border-brand-600 bg-brand-600 px-3 py-1.5 text-xs font-bold text-white disabled:cursor-not-allowed disabled:opacity-60`}
      >
        {open ? (generatePending || qrLoading ? 'Loading...' : 'Hide QR') : 'View QR'}
      </button>
      <button
        type="button"
        disabled={regeneratePending}
        onClick={onRegenerate}
        className={`${stacked ? 'flex-1' : ''} cursor-pointer rounded-xl border border-amber-500 bg-amber-50 px-3 py-1.5 text-xs font-bold text-amber-800 disabled:cursor-not-allowed disabled:opacity-60`}
      >
        {regenerateBusy ? 'Regenerating...' : 'Regenerate QR'}
      </button>
      {student.needsCheckoutCorrection && (
        <button
          type="button"
          disabled={approvePending}
          onClick={onApprove}
          className={`${stacked ? 'w-full' : ''} cursor-pointer rounded-xl border border-emerald-600 bg-emerald-50 px-3 py-1.5 text-xs font-bold text-emerald-800 disabled:cursor-not-allowed disabled:opacity-60`}
        >
          {approveBusy ? 'Approving...' : 'Approve check-out'}
        </button>
      )}
    </div>
  )
}

function StudentAvatar({ student }: { student: EmployerRosterStudent }) {
  if (student.profileImageUrl) {
    return (
      <img
        src={student.profileImageUrl}
        alt=""
        className="h-10 w-10 rounded-full object-cover"
      />
    )
  }

  return (
    <span className="flex h-10 w-10 items-center justify-center rounded-full bg-brand-100 text-xs font-extrabold text-brand-700">
      {initials(student.fullName)}
    </span>
  )
}
