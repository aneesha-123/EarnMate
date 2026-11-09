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
  getWeeklyRoster,
  scanStudentQr,
  type EmployerRosterStudent,
} from '../../../services/rosterService'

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
  return new Date(value).toLocaleString('en-IN', {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
    hour: 'numeric',
    minute: '2-digit',
  })
}

function formatClock(value: string | null) {
  if (!value) return '—'
  return new Date(value).toLocaleTimeString('en-IN', { hour: 'numeric', minute: '2-digit' })
}

function formatShiftDate(value: string) {
  return new Date(value).toLocaleDateString('en-IN', {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
    year: 'numeric',
  })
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
  if (status === 'Checked Out') return 'bg-emerald-50 text-emerald-700'
  if (status === 'Checked In') return 'bg-sky-50 text-sky-700'
  return 'bg-amber-50 text-amber-700'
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
      setScanNotice(response.message || 'Student checked in successfully.')
      setScannerOpen(false)
      return queryClient.invalidateQueries({ queryKey: ['employer-roster'] })
    },
    onError: (error) => {
      setScanNotice('')
      setScanError(readApiError(error) || 'Check-in failed.')
      setScannerOpen(false)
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

  function moveWeek(days: number) {
    setWeekStart((current) => addDays(current, days))
    setQrOpenId(null)
    setQrError('')
    setQrMessage('')
    setQrImage('')
    setScanNotice('')
    setScanError('')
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

  return (
    <main className="mx-auto max-w-[1440px] px-4 py-5 lg:px-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-extrabold tracking-tight">Weekly Roster</h1>
          <p className="mt-2 text-sm font-medium text-slate-500">
            Hired students for each shift this week, with check-in and check-out status.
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
            className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-bold text-slate-600"
          >
            Previous
          </button>
          <button
            type="button"
            onClick={() => {
              setWeekStart(startOfWeek(new Date()))
              closeQr()
            }}
            className="cursor-pointer rounded-xl border border-brand-200 bg-brand-50 px-3 py-2 text-sm font-bold text-brand-700"
          >
            This week
          </button>
          <button
            type="button"
            onClick={() => moveWeek(7)}
            className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-bold text-slate-600"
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

      <div className="mt-5 space-y-4">
        {(rosterQuery.isPending || rosterQuery.isFetching) && !rosterQuery.isSuccess && (
          <p className="rounded-2xl border border-slate-200 bg-white p-6 text-sm font-semibold text-slate-500">
            Loading weekly roster.
          </p>
        )}
        {rosterQuery.isError && (
          <p className="rounded-2xl border border-rose-200 bg-white p-6 text-sm font-semibold text-rose-600">
            {readApiError(rosterQuery.error) || 'Weekly roster could not be loaded.'}
          </p>
        )}
        {rosterQuery.isSuccess && hiredCount === 0 && (
          <div className="rounded-2xl border border-dashed border-brand-200 bg-white px-6 py-12 text-center">
            <p className="text-lg font-extrabold text-slate-800">No hired students this week</p>
            <p className="mt-2 text-sm font-medium text-slate-500">
              Confirm a hire from Candidates after the student accepts the offer. They will show up here for the
              shift week.
            </p>
          </div>
        )}

        {shifts.map((shift) => (
          <section key={shift.shiftId} className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm">
            <div className="flex flex-wrap items-start justify-between gap-3 border-b border-brand-50 bg-brand-50/70 px-4 py-3">
              <div>
                <h2 className="text-base font-extrabold text-brand-700">{shift.title}</h2>
                <p className="mt-1 text-xs font-semibold text-slate-500">
                  {formatShiftWhen(shift.startsAt)} – {formatShiftWhen(shift.endsAt)}
                </p>
              </div>
              <span className="rounded-full bg-white px-2.5 py-1 text-[11px] font-bold text-brand-700">
                {shift.students.length}/{shift.studentsNeeded} hired
              </span>
            </div>

            <div className="hidden overflow-x-auto md:block">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-[11px] font-bold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th className="px-4 py-3">Student</th>
                    <th className="px-4 py-3">Shift</th>
                    <th className="px-4 py-3">Date</th>
                    <th className="px-4 py-3">Check-in</th>
                    <th className="px-4 py-3">Check-out</th>
                    <th className="px-4 py-3">Status</th>
                    <th className="px-4 py-3">Action</th>
                  </tr>
                </thead>
                <tbody>
                  {shift.students.map((student) => (
                    <tr key={student.applicationId} className="border-t border-slate-100 align-middle">
                      <td className="px-4 py-3">
                        <div className="flex items-center gap-3">
                          <StudentAvatar student={student} />
                          <span className="font-bold text-slate-900">{student.fullName}</span>
                        </div>
                      </td>
                      <td className="px-4 py-3 font-semibold text-slate-700">{student.shiftTitle}</td>
                      <td className="px-4 py-3 font-semibold text-slate-600">{formatShiftDate(student.shiftDate)}</td>
                      <td className="px-4 py-3 font-semibold text-slate-600">{formatClock(student.checkedInAt)}</td>
                      <td className="px-4 py-3 font-semibold text-slate-600">{formatClock(student.checkedOutAt)}</td>
                      <td className="px-4 py-3">
                        <span className={`rounded-full px-2.5 py-1 text-[11px] font-bold ${attendanceTone(student.attendanceStatus)}`}>
                          {student.attendanceStatus}
                        </span>
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex flex-wrap gap-2">
                          <button
                            type="button"
                            disabled={
                              (generateQr.isPending || regenerateQr.isPending) &&
                              qrOpenId === student.applicationId
                            }
                            onClick={() => (qrOpenId === student.applicationId ? closeQr() : openQr(student))}
                            className="cursor-pointer rounded-xl border border-brand-600 bg-brand-600 px-3 py-1.5 text-xs font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
                          >
                            {qrOpenId === student.applicationId
                              ? generateQr.isPending || qrQuery.isPending
                                ? 'Loading...'
                                : 'Hide QR'
                              : 'View QR'}
                          </button>
                          <button
                            type="button"
                            disabled={regenerateQr.isPending}
                            onClick={() => regenerateQr.mutate(student.applicationId)}
                            className="cursor-pointer rounded-xl border border-amber-500 bg-amber-50 px-3 py-1.5 text-xs font-bold text-amber-800 disabled:cursor-not-allowed disabled:opacity-60"
                          >
                            {regenerateQr.isPending && regenerateQr.variables === student.applicationId
                              ? 'Regenerating...'
                              : 'Regenerate QR'}
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <div className="space-y-3 p-4 md:hidden">
              {shift.students.map((student) => (
                <article key={student.applicationId} className="rounded-xl border border-slate-200 bg-slate-50/60 p-3">
                  <div className="flex items-start justify-between gap-3">
                    <div className="flex items-center gap-3">
                      <StudentAvatar student={student} />
                      <div>
                        <p className="text-sm font-extrabold text-slate-900">{student.fullName}</p>
                        <p className="text-xs font-semibold text-slate-500">{student.shiftTitle}</p>
                      </div>
                    </div>
                    <span className={`rounded-full px-2.5 py-1 text-[11px] font-bold ${attendanceTone(student.attendanceStatus)}`}>
                      {student.attendanceStatus}
                    </span>
                  </div>
                  <dl className="mt-3 grid grid-cols-2 gap-2 text-xs">
                    <div>
                      <dt className="font-bold uppercase tracking-wide text-slate-400">Date</dt>
                      <dd className="mt-0.5 font-semibold text-slate-700">{formatShiftDate(student.shiftDate)}</dd>
                    </div>
                    <div>
                      <dt className="font-bold uppercase tracking-wide text-slate-400">Check-in</dt>
                      <dd className="mt-0.5 font-semibold text-slate-700">{formatClock(student.checkedInAt)}</dd>
                    </div>
                    <div>
                      <dt className="font-bold uppercase tracking-wide text-slate-400">Check-out</dt>
                      <dd className="mt-0.5 font-semibold text-slate-700">{formatClock(student.checkedOutAt)}</dd>
                    </div>
                  </dl>
                  <div className="mt-3 flex flex-wrap gap-2">
                    <button
                      type="button"
                      disabled={
                        (generateQr.isPending || regenerateQr.isPending) &&
                        qrOpenId === student.applicationId
                      }
                      onClick={() => (qrOpenId === student.applicationId ? closeQr() : openQr(student))}
                      className="flex-1 cursor-pointer rounded-xl border border-brand-600 bg-brand-600 px-3 py-2 text-xs font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
                    >
                      {qrOpenId === student.applicationId
                        ? generateQr.isPending || qrQuery.isPending
                          ? 'Loading...'
                          : 'Hide QR'
                        : 'View QR'}
                    </button>
                    <button
                      type="button"
                      disabled={regenerateQr.isPending}
                      onClick={() => regenerateQr.mutate(student.applicationId)}
                      className="flex-1 cursor-pointer rounded-xl border border-amber-500 bg-amber-50 px-3 py-2 text-xs font-bold text-amber-800 disabled:cursor-not-allowed disabled:opacity-60"
                    >
                      {regenerateQr.isPending && regenerateQr.variables === student.applicationId
                        ? 'Regenerating...'
                        : 'Regenerate QR'}
                    </button>
                  </div>
                </article>
              ))}
            </div>

            {qrOpenId != null && shift.students.some((student) => student.applicationId === qrOpenId) && (
              <div className="border-t border-slate-100 bg-brand-50/50 px-4 py-4 text-center">
                {qrError && <p className="text-xs font-semibold text-rose-600">{qrError}</p>}
                {qrMessage && <p className="mb-2 text-xs font-semibold text-brand-700">{qrMessage}</p>}
                {(generateQr.isPending || regenerateQr.isPending || qrQuery.isPending) && !qrError && (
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
                {!generateQr.isPending && !qrQuery.isPending && !qrError && qrQuery.data && !qrQuery.data.generated && (
                  <p className="text-xs font-semibold text-slate-600">QR code is not ready yet.</p>
                )}
              </div>
            )}
          </section>
        ))}
      </div>
    </main>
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
