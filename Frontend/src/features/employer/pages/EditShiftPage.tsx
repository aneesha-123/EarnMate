import { useEffect, useState, type ReactNode } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { paymentKeys } from '../paymentKeys'
import {
  isApiConflictError,
  readApiError,
  readPublishConflictSlots,
} from '../../../services/authService'
import {
  areAllRequiredSlotsFunded,
  getPaymentsByShift,
} from '../../../services/paymentService'
import { getHourlyRates, getShift, getShiftRoles, getSkills, publishShift, updateShift } from '../../../services/shiftService'
import {
  customWindow,
  formatClockLabel,
  formatCustomLabel,
  partsFromApiDateTime,
  todayInputValue,
  toLocalIso,
} from '../../../utils/shiftSchedule'
import { DraftShiftPaymentsPanel } from '../components/DraftShiftPaymentsPanel'

const roleIcons = ['☕', '🧾', '👨‍🍳', '⚡', '📦']

const presets = [
  { label: 'Today', time: '4:30 – 8:30 PM', hours: 4 },
  { label: 'Tomorrow', time: '7:00 – 11:00 AM', hours: 4 },
  { label: 'Tomorrow', time: '4:30 – 8:30 PM', hours: 4, prime: true },
  { label: 'Saturday', time: '10:00 AM – 3:00 PM', hours: 5 },
]

const presetClocks = [
  [16, 30],
  [7, 0],
  [16, 30],
  [10, 0],
]

type Notice = {
  text: string
  tone: 'success' | 'error'
  id: number
}

function shiftWindow(presetIndex: number, hours: number) {
  const start = new Date()
  start.setSeconds(0, 0)
  if (presetIndex === 1 || presetIndex === 2) start.setDate(start.getDate() + 1)
  if (presetIndex === 3) {
    const daysUntilSaturday = (6 - start.getDay() + 7) % 7 || 7
    start.setDate(start.getDate() + daysUntilSaturday)
  }
  const clock = presetClocks[presetIndex] ?? [16, 30]
  start.setHours(clock[0], clock[1], 0, 0)
  const end = new Date(start.getTime() + hours * 60 * 60 * 1000)
  return { startsAt: toLocalIso(start), endsAt: toLocalIso(end) }
}

function matchingPreset(startsAt: string, endsAt: string) {
  const startParts = partsFromApiDateTime(startsAt)
  const endParts = partsFromApiDateTime(endsAt)
  const [startHour, startMinute] = startParts.time.split(':').map(Number)
  const [endHour, endMinute] = endParts.time.split(':').map(Number)
  const hours = endHour + endMinute / 60 - (startHour + startMinute / 60)
  return presets.findIndex((item, index) => {
    const clock = presetClocks[index]
    return clock[0] === startHour && clock[1] === startMinute && Math.abs(item.hours - hours) < 0.2
  })
}

function formatSavedWindow(startsAt: string, endsAt: string) {
  const startParts = partsFromApiDateTime(startsAt)
  const endParts = partsFromApiDateTime(endsAt)
  const [year, month, day] = startParts.date.split('-').map(Number)
  const when = new Date(year, month - 1, day)
  const [sh, sm] = startParts.time.split(':').map(Number)
  const [eh, em] = endParts.time.split(':').map(Number)
  return {
    label: when.toLocaleDateString('en-IN', { day: 'numeric', month: 'short' }),
    time: `${formatClockLabel(startParts.time)} – ${formatClockLabel(endParts.time)}`,
    hours: Math.max(eh + em / 60 - (sh + sm / 60), 0),
  }
}

export function EditShiftPage() {
  const { shiftId: shiftIdParam } = useParams()
  const shiftId = Number(shiftIdParam)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const validId = Number.isInteger(shiftId) && shiftId > 0

  const shiftQuery = useQuery({
    queryKey: ['employer-shift', shiftId],
    queryFn: () => getShift(shiftId),
    enabled: validId,
  })
  const paymentsQuery = useQuery({
    queryKey: paymentKeys.byShift(shiftId),
    queryFn: () => getPaymentsByShift(shiftId),
    enabled: validId,
  })
  const rolesQuery = useQuery({ queryKey: ['shift-roles'], queryFn: getShiftRoles })
  const skillsQuery = useQuery({ queryKey: ['skills'], queryFn: getSkills })
  const ratesQuery = useQuery({ queryKey: ['hourly-rates'], queryFn: getHourlyRates })

  const roleOptions = rolesQuery.data ?? []
  const skillOptions = skillsQuery.data ?? []
  const rateOptions = ratesQuery.data ?? []
  const shift = shiftQuery.data

  const [ready, setReady] = useState(false)
  const [shiftRoleId, setShiftRoleId] = useState<number | null>(null)
  const [customRoleName, setCustomRoleName] = useState('')
  const [students, setStudents] = useState(1)
  const [preset, setPreset] = useState(2)
  const [presetTouched, setPresetTouched] = useState(false)
  const [scheduleMode, setScheduleMode] = useState<'preset' | 'custom'>('preset')
  const [customDate, setCustomDate] = useState(todayInputValue)
  const [customStartTime, setCustomStartTime] = useState('16:30')
  const [customEndTime, setCustomEndTime] = useState('20:30')
  const [hourlyRateId, setHourlyRateId] = useState<number | null>(null)
  const [skillIds, setSkillIds] = useState<number[]>([])
  const [floorStation, setFloorStation] = useState('Floor Bar & Pour-over')
  const [radiusKm, setRadiusKm] = useState(2)
  const [isUrgent, setIsUrgent] = useState(false)
  const [savedWindow, setSavedWindow] = useState({ startsAt: '', endsAt: '' })
  const [updating, setUpdating] = useState(false)
  const [publishing, setPublishing] = useState(false)
  const [canPublish, setCanPublish] = useState(false)
  const [status, setStatus] = useState('Draft')
  const [notice, setNotice] = useState<Notice | null>(null)

  useEffect(() => {
    if (!shift || ready) return
    const matched = matchingPreset(shift.startsAt, shift.endsAt)
    const startParts = partsFromApiDateTime(shift.startsAt)
    const endParts = partsFromApiDateTime(shift.endsAt)
    setShiftRoleId(shift.shiftRoleId)
    setCustomRoleName(shift.customRoleName ?? '')
    setStudents(shift.studentsNeeded)
    setPreset(matched >= 0 ? matched : 2)
    setScheduleMode(matched >= 0 ? 'preset' : 'custom')
    setCustomDate(startParts.date)
    setCustomStartTime(startParts.time)
    setCustomEndTime(endParts.time)
    setPresetTouched(false)
    setHourlyRateId(shift.hourlyRateId)
    setSkillIds(shift.skills.map((skill) => skill.id))
    setFloorStation(shift.floorStation || 'Floor Bar & Pour-over')
    setRadiusKm(shift.radiusKm || 2)
    setIsUrgent(shift.isUrgent)
    setSavedWindow({ startsAt: shift.startsAt, endsAt: shift.endsAt })
    setStatus(shift.status)
    setCanPublish(false)
    setReady(true)
  }, [shift, ready])

  useEffect(() => {
    if (!notice) return
    const timer = window.setTimeout(() => setNotice(null), 2000)
    return () => window.clearTimeout(timer)
  }, [notice])

  let customHours = 0
  try {
    if (scheduleMode === 'custom' && customDate && customStartTime && customEndTime) {
      customHours = customWindow(customDate, customStartTime, customEndTime).hours
    }
  } catch {
    customHours = 0
  }
  const savedLabel = savedWindow.startsAt ? formatSavedWindow(savedWindow.startsAt, savedWindow.endsAt) : null
  const hours =
    scheduleMode === 'custom'
      ? customHours
      : presetTouched
        ? (presets[preset]?.hours ?? 4)
        : (savedLabel?.hours ?? presets[preset]?.hours ?? 4)
  const selectedRole = roleOptions.find((item) => item.id === shiftRoleId)
  const selectedRate = rateOptions.find((item) => item.id === hourlyRateId)
  const rateAmount = selectedRate?.amount ?? shift?.hourlyRateAmount ?? 0
  const total = hours * rateAmount * students
  const windowLabel =
    scheduleMode === 'custom'
      ? {
          label: formatCustomLabel(customDate, customStartTime, customEndTime),
          time: `${formatClockLabel(customStartTime)} – ${formatClockLabel(customEndTime)}`,
        }
      : presetTouched
        ? presets[preset]
        : savedLabel ?? presets[preset]
  const loadError = shiftQuery.error ?? rolesQuery.error ?? skillsQuery.error ?? ratesQuery.error
  const loading = validId && !ready && !loadError

  const editable = status !== 'Published'
  const savedStudentsNeeded = shift?.studentsNeeded ?? students
  const allSlotsFunded = areAllRequiredSlotsFunded(
    savedStudentsNeeded,
    paymentsQuery.data ?? [],
  )
  const publishReady =
    canPublish && allSlotsFunded && students === savedStudentsNeeded && status === 'Draft'

  function showNotice(text: string, tone: Notice['tone']) {
    setNotice({ text, tone, id: Date.now() })
  }

  function toggleSkill(id: number) {
    setSkillIds((current) => (current.includes(id) ? current.filter((item) => item !== id) : [...current, id]))
  }

  async function onUpdate() {
    if (!editable) return
    if ((shiftRoleId == null && !customRoleName.trim()) || hourlyRateId == null || skillIds.length === 0) {
      showNotice('Choose a role, a rate, and at least one skill.', 'error')
      return
    }
    setUpdating(true)
    try {
      const timing =
        scheduleMode === 'custom'
          ? customWindow(customDate, customStartTime, customEndTime)
          : presetTouched
            ? shiftWindow(preset, hours)
            : savedWindow
      await updateShift(shiftId, {
        shiftRoleId,
        customRoleName: shiftRoleId == null ? customRoleName.trim() : '',
        studentsNeeded: students,
        floorStation,
        startsAt: timing.startsAt,
        endsAt: timing.endsAt,
        isUrgent,
        hourlyRateId,
        skillIds,
        radiusKm,
      })
      setSavedWindow({ startsAt: timing.startsAt, endsAt: timing.endsAt })
      setPresetTouched(false)
      setCanPublish(status !== 'Published')
      await queryClient.invalidateQueries({ queryKey: ['employer-shift', shiftId] })
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(shiftId) })
      showNotice(
        'Shift updated. Eligible unpaid payment amounts were refreshed from the server when pricing changed. Funded amounts are never changed.',
        'success',
      )
    } catch (error) {
      // Prefer API body message (incl. 409 capacity/reprice conflicts). Do not reset form state.
      const message = readApiError(error)
      showNotice(
        isApiConflictError(error)
          ? message
          : message || 'Shift could not be updated.',
        'error',
      )
    } finally {
      setUpdating(false)
    }
  }

  async function onPublish() {
    if (!publishReady) return
    setPublishing(true)
    try {
      await publishShift(shiftId)
      setStatus('Published')
      setCanPublish(false)
      await queryClient.invalidateQueries({ queryKey: ['employer-shift', shiftId] })
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(shiftId) })
      await queryClient.invalidateQueries({ queryKey: ['employer-shifts'] })
      showNotice('Shift published.', 'success')
    } catch (error) {
      // Never mark Published on failure — backend is the source of truth.
      const slots = readPublishConflictSlots(error)
      const message = readApiError(error)
      showNotice(
        isApiConflictError(error) && slots.length > 0
          ? `${message} Unfunded slots: ${slots.join(', ')}.`
          : message,
        'error',
      )
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(shiftId) })
      await queryClient.invalidateQueries({ queryKey: ['employer-shift', shiftId] })
    } finally {
      setPublishing(false)
    }
  }

  return (
    <div className="font-sans text-slate-900">
      <main className="mx-auto max-w-[1440px] px-4 py-5 lg:px-6">
        <div>
          <h1 className="text-3xl font-extrabold tracking-tight">Edit Shift</h1>
        </div>

        {!validId && <p className="mt-4 text-sm font-semibold text-rose-600">Shift was not found.</p>}
        {loading && <p className="mt-4 text-sm font-medium text-slate-500">Loading shift...</p>}
        {loadError && <p className="mt-4 text-sm font-semibold text-rose-600">{readApiError(loadError)}</p>}

        {ready && (
          <div className="mt-5 grid items-start gap-5 xl:grid-cols-[minmax(0,1fr)_340px]">
            <div className="space-y-5">
            <fieldset disabled={!editable} className="space-y-5 border-0 p-0 disabled:opacity-70">
              <Section number="1" title="Shift Role & Workstation">
                <p className="text-xs font-semibold text-slate-500">Select Role Preset</p>
                <div className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                  {roleOptions.map((item, index) => (
                    <button
                      key={item.id}
                      type="button"
                      onClick={() => {
                        setShiftRoleId(item.id)
                        setCustomRoleName('')
                      }}
                      className={`cursor-pointer rounded-2xl border px-3 py-3 text-left text-sm font-bold ${
                        shiftRoleId === item.id
                          ? 'border-brand-200 bg-brand-50 text-brand-700'
                          : 'border-slate-200 bg-white text-slate-700'
                      }`}
                    >
                      <span className="mr-2">{roleIcons[index] ?? '•'}</span>
                      {item.name}
                    </button>
                  ))}
                </div>

                <div className="mt-5 grid gap-4 sm:grid-cols-2">
                  <label className="block">
                    <span className="text-xs font-semibold text-slate-500">Students Needed</span>
                    <div className="mt-2 flex items-center justify-between rounded-2xl border border-slate-200 bg-slate-50 px-3 py-2">
                      <button
                        type="button"
                        onClick={() => setStudents((count) => Math.max(1, count - 1))}
                        className="flex h-8 w-8 cursor-pointer items-center justify-center rounded-lg border border-slate-200 bg-white text-lg font-bold text-slate-600"
                      >
                        −
                      </button>
                      <span className="text-sm font-bold">
                        {students} scholar{students === 1 ? '' : 's'}
                      </span>
                      <button
                        type="button"
                        onClick={() => setStudents((count) => Math.min(20, count + 1))}
                        className="flex h-8 w-8 cursor-pointer items-center justify-center rounded-lg bg-brand-600 text-lg font-bold text-white"
                      >
                        +
                      </button>
                    </div>
                  </label>
                  <div>
                    <span className="text-xs font-semibold text-slate-500">Floor & Station</span>
                    <div className="mt-2 rounded-2xl border border-slate-200 bg-slate-50 px-3 py-3">
                      <p className="text-sm font-bold">{floorStation}</p>
                      <p className="text-xs font-medium text-slate-400">Karma Jhamsikhel (Ward 3) · 0.8km Pulchowk</p>
                    </div>
                  </div>
                </div>
              </Section>

              <Section number="2" title="Zero-Clash Schedule">
                <p className="text-xs font-semibold text-slate-500">Quick Timing Presets</p>
                <div className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  {presets.map((item, index) => (
                    <button
                      key={`${item.label}-${item.time}`}
                      type="button"
                      onClick={() => {
                        setPreset(index)
                        setPresetTouched(true)
                        setScheduleMode('preset')
                      }}
                      className={`cursor-pointer rounded-2xl border px-3 py-3 text-left ${
                        scheduleMode === 'preset' &&
                        preset === index &&
                        (presetTouched || matchingPreset(savedWindow.startsAt, savedWindow.endsAt) === index)
                          ? 'border-brand-300 bg-brand-50'
                          : 'border-slate-200 bg-white'
                      }`}
                    >
                      <p className="text-[11px] font-bold uppercase tracking-wide text-slate-400">{item.label}</p>
                      <p className="mt-1 text-sm font-extrabold text-slate-900">{item.time}</p>
                      <p className="mt-1 text-xs font-semibold text-slate-500">
                        {item.hours.toFixed(1)} hrs{item.prime ? ' (Prime)' : ''}
                      </p>
                    </button>
                  ))}
                </div>

                <div
                  className={`mt-4 rounded-2xl border px-4 py-4 ${
                    scheduleMode === 'custom' ? 'border-brand-300 bg-brand-50/60' : 'border-slate-200 bg-white'
                  }`}
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <p className="text-xs font-semibold text-slate-500">Or choose a date and time</p>
                    <button
                      type="button"
                      onClick={() => setScheduleMode('custom')}
                      className={`cursor-pointer rounded-full px-3 py-1 text-[11px] font-bold ${
                        scheduleMode === 'custom' ? 'bg-brand-600 text-white' : 'bg-slate-100 text-slate-600'
                      }`}
                    >
                      Custom schedule
                    </button>
                  </div>
                  <div className="mt-3 grid gap-3 sm:grid-cols-3">
                    <label className="block">
                      <span className="text-[11px] font-bold uppercase tracking-wide text-slate-400">Date</span>
                      <input
                        type="date"
                        value={customDate}
                        min={todayInputValue()}
                        onChange={(event) => {
                          setCustomDate(event.target.value)
                          setScheduleMode('custom')
                          setPresetTouched(true)
                        }}
                        onFocus={() => {
                          setScheduleMode('custom')
                          setPresetTouched(true)
                        }}
                        className="mt-1 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-800 outline-none focus:border-brand-400"
                      />
                    </label>
                    <label className="block">
                      <span className="text-[11px] font-bold uppercase tracking-wide text-slate-400">Start time</span>
                      <input
                        type="time"
                        value={customStartTime}
                        onChange={(event) => {
                          setCustomStartTime(event.target.value)
                          setScheduleMode('custom')
                          setPresetTouched(true)
                        }}
                        onFocus={() => {
                          setScheduleMode('custom')
                          setPresetTouched(true)
                        }}
                        className="mt-1 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-800 outline-none focus:border-brand-400"
                      />
                    </label>
                    <label className="block">
                      <span className="text-[11px] font-bold uppercase tracking-wide text-slate-400">End time</span>
                      <input
                        type="time"
                        value={customEndTime}
                        onChange={(event) => {
                          setCustomEndTime(event.target.value)
                          setScheduleMode('custom')
                          setPresetTouched(true)
                        }}
                        onFocus={() => {
                          setScheduleMode('custom')
                          setPresetTouched(true)
                        }}
                        className="mt-1 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-semibold text-slate-800 outline-none focus:border-brand-400"
                      />
                    </label>
                  </div>
                  {scheduleMode === 'custom' && (
                    <p className="mt-3 text-xs font-semibold text-slate-500">
                      {hours > 0
                        ? `${hours % 1 === 0 ? hours.toFixed(0) : hours.toFixed(1)} hrs selected · ${formatCustomLabel(customDate, customStartTime, customEndTime)}`
                        : 'End time must be after start time.'}
                    </p>
                  )}
                </div>
              </Section>

              <Section number="3" title="Compensation & Escrow Deposit">
                <p className="text-xs font-semibold text-slate-500">Shift Hourly Rate</p>
                <div className="mt-3 flex flex-wrap gap-2">
                  {rateOptions.map((item) => (
                    <button
                      key={item.id}
                      type="button"
                      onClick={() => setHourlyRateId(item.id)}
                      className={`cursor-pointer rounded-full px-4 py-2 text-sm font-bold ${
                        hourlyRateId === item.id
                          ? 'bg-brand-600 text-white'
                          : 'border border-slate-200 bg-white text-slate-700'
                      }`}
                    >
                      ₹ {item.amount}/hr{item.isRecommended ? ' (Recommended)' : ''}
                    </button>
                  ))}
                </div>
                <p className="mt-3 text-xs font-semibold text-emerald-600">India Labor 2074 Compliant (Min ₹ 180/hr)</p>

                <div className="mt-4 rounded-2xl bg-slate-50 px-4 py-4">
                  <div className="flex items-end justify-between gap-3">
                    <div>
                      <p className="text-xs font-semibold text-slate-500">Formula Breakdown</p>
                      <p className="mt-1 text-sm font-bold text-slate-700">
                        {hours.toFixed(1)} hrs × ₹ {rateAmount}/hr × {students} scholar{students === 1 ? '' : 's'}
                      </p>
                    </div>
                    <div className="text-right">
                      <p className="text-xs font-semibold text-slate-500">Total Shift Escrow Commitment</p>
                      <p className="text-2xl font-extrabold text-brand-700">₹ {total.toLocaleString('en-IN')}</p>
                    </div>
                  </div>
                  <p className="mt-3 text-xs font-medium text-slate-500">
                    Secured via India National Clearinghouse Escrow. Transferred instantly upon shift sign-off.
                  </p>
                </div>
              </Section>

              <Section number="4" title="Skills & Campus Filter" aside="Ward 3 (Jhamsikhel Radius)">
                <p className="text-xs font-semibold text-slate-500">
                  Required Competencies <span className="text-rose-500">*</span>
                </p>
                <div className="mt-3 flex flex-wrap gap-2">
                  {skillOptions.map((skill) => {
                    const active = skillIds.includes(skill.id)
                    return (
                      <button
                        key={skill.id}
                        type="button"
                        onClick={() => toggleSkill(skill.id)}
                        className={`cursor-pointer rounded-full px-3 py-1.5 text-xs font-bold ${
                          active ? 'bg-brand-600 text-white' : 'border border-slate-200 bg-white text-slate-600'
                        }`}
                      >
                        {active ? '✓ ' : ''}
                        {skill.name}
                        {skill.name === 'Punctual' ? '  +2 / Bachelor' : ''}
                      </button>
                    )
                  })}
                </div>
                <div className="mt-4 flex items-center justify-between gap-3">
                  <div>
                    <p className="text-xs font-semibold text-slate-500">Target Scholar Radius</p>
                    <p className="mt-1 text-sm font-medium text-slate-600">
                      Pulchowk, Patan Dhoka, Sanepa & Kupondole campus zones
                    </p>
                  </div>
                  <span className="rounded-full border border-slate-200 px-3 py-1 text-xs font-bold text-slate-600">
                    &lt; {radiusKm.toFixed(1)} km
                  </span>
                </div>
              </Section>
            </fieldset>

            {shift && (
              <div className="mt-5">
                <DraftShiftPaymentsPanel
                  shiftId={shift.id}
                  studentsNeeded={shift.studentsNeeded}
                  isDraft={status === 'Draft'}
                  onNotice={showNotice}
                />
                {editable && students !== shift.studentsNeeded && (
                  <p className="mt-2 text-xs font-semibold text-amber-700">
                    Students Needed in the form ({students}) differs from the saved shift (
                    {shift.studentsNeeded}). Update the shift to sync slot capacity before creating
                    payments for new slots.
                  </p>
                )}
              </div>
            )}

            <div className="mt-5 flex flex-wrap items-center gap-3">
                <button
                  type="button"
                  onClick={onUpdate}
                  disabled={!editable || updating || publishing}
                  className="cursor-pointer rounded-xl bg-brand-600 px-5 py-3 text-sm font-extrabold text-white shadow-sm disabled:cursor-not-allowed disabled:opacity-60"
                >
                  {updating ? 'Updating…' : 'Update Shift'}
                </button>
                <button
                  type="button"
                  onClick={onPublish}
                  disabled={!editable || !publishReady || publishing || updating}
                  className="cursor-pointer rounded-xl border border-brand-600 bg-white px-5 py-3 text-sm font-extrabold text-brand-700 shadow-sm disabled:cursor-not-allowed disabled:opacity-60"
                  title={
                    !allSlotsFunded
                      ? 'Every student slot must have a funded payment before publish.'
                      : students !== savedStudentsNeeded
                        ? 'Update the shift to sync Students Needed before publish.'
                        : !canPublish
                          ? 'Update the draft successfully before publish.'
                          : undefined
                  }
                >
                  {publishing ? 'Publishing…' : 'Publish'}
                </button>
                <button
                  type="button"
                  onClick={() => navigate('/employer/shifts')}
                  className="cursor-pointer px-3 py-3 text-sm font-semibold text-slate-500"
                >
                  Back to My Shifts
                </button>
            </div>
            </div>

            <aside className="space-y-4">
              <article className="rounded-3xl border border-slate-200 bg-white p-4 shadow-sm">
                <div className="text-right text-[11px] font-bold uppercase tracking-wide">
                  <span className="text-emerald-600">Instant Escrow Ready</span>
                </div>
                <div className="mt-4 flex items-center gap-3">
                  <span className="flex h-11 w-11 items-center justify-center rounded-2xl bg-brand-600 text-sm font-extrabold text-white">
                    KC
                  </span>
                  <div>
                    <p className="text-sm font-extrabold">Karma Coffee Roasters</p>
                    <p className="text-xs font-medium text-slate-500">Jhamsikhel, Ward 3 · 0.8km away</p>
                  </div>
                </div>
                <h2 className="mt-4 text-xl font-extrabold tracking-tight">
                  {selectedRole?.name || customRoleName || 'Select a role'}
                </h2>
                <p className="mt-1 text-2xl font-extrabold text-brand-700">
                  ₹ {total.toLocaleString('en-IN')}{' '}
                  <span className="text-sm font-semibold text-slate-400">
                    (₹ {rateAmount}/hr × {hours.toFixed(0)}hrs)
                  </span>
                </p>
                <div className="mt-4 grid grid-cols-2 gap-3 text-sm">
                  <div>
                    <p className="text-[11px] font-bold uppercase text-slate-400">Shift Window</p>
                    <p className="mt-1 font-bold">{windowLabel?.label}</p>
                    <p className="font-semibold text-slate-600">{windowLabel?.time}</p>
                  </div>
                  <div>
                    <p className="text-[11px] font-bold uppercase text-slate-400">Escrow Guarantee</p>
                    <p className="mt-1 font-bold text-emerald-600">Locked in Escrow</p>
                  </div>
                </div>
                <p className="mt-4 rounded-xl bg-emerald-50 px-3 py-2 text-xs font-bold text-emerald-700">
                  Zero TU/KU College Exam & Class Clashes Verified
                </p>
              </article>
            </aside>
          </div>
        )}
      </main>
      {notice && (
        <div className="pointer-events-none fixed inset-0 z-50 flex items-center justify-center px-4">
          <div className="flex min-h-[145px] w-[340px] items-center justify-center rounded-3xl border border-slate-200 bg-white p-5 text-center font-sans shadow-sm">
            <p className={`text-sm font-extrabold ${notice.tone === 'success' ? 'text-slate-900' : 'text-rose-600'}`}>
              {notice.text}
            </p>
          </div>
        </div>
      )}
    </div>
  )
}

function Section({
  number,
  title,
  aside,
  children,
}: {
  number: string
  title: string
  aside?: ReactNode
  children: ReactNode
}) {
  return (
    <section className="rounded-3xl border border-slate-200 bg-white p-5 shadow-sm">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <h2 className="flex items-center gap-2 text-base font-extrabold">
          <span className="flex h-7 w-7 items-center justify-center rounded-full bg-brand-600 text-xs font-bold text-white">
            {number}
          </span>
          {title}
        </h2>
        {aside && <p className="text-xs font-semibold text-slate-500">{aside}</p>}
      </div>
      {children}
    </section>
  )
}
