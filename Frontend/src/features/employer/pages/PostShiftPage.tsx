import { useEffect, useState, type ReactNode } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import {
  isApiConflictError,
  readApiError,
  readPublishConflictSlots,
} from '../../../services/authService'
import {
  areAllRequiredSlotsFunded,
  getPaymentsByShift,
} from '../../../services/paymentService'
import {
  getHourlyRates,
  getShiftRoles,
  getSkills,
  publishShift,
  saveShiftDraft,
} from '../../../services/shiftService'
import { DraftShiftPaymentsPanel } from '../components/DraftShiftPaymentsPanel'
import { paymentKeys } from '../paymentKeys'
import {
  customWindow,
  formatClockLabel,
  formatCustomLabel,
  todayInputValue,
  toLocalIso,
} from '../../../utils/shiftSchedule'

const roleIcons = ['☕', '🧾', '👨‍🍳', '⚡', '📦']
const floorStation = 'Floor Bar & Pour-over'
const radii = [
  { km: 1, label: '< 1.0 km', zones: 'Pulchowk campus zone' },
  { km: 2, label: '< 2.0 km', zones: 'Pulchowk, Patan Dhoka, Sanepa & Kupondole campus zones' },
  { km: 5, label: '< 5.0 km', zones: 'Jhamsikhel, Patan, Lagankhel & Kupondole campus zones' },
  { km: 10, label: '< 10.0 km', zones: 'Kathmandu and Patan campus zones' },
]
const defaultSkillNames = ['Barista Experience', 'eSewa / FonePay POS', 'Punctual']

const presets = [
  { label: 'Today', time: '4:30 – 8:30 PM', hours: 4 },
  { label: 'Tomorrow', time: '7:00 – 11:00 AM', hours: 4 },
  { label: 'Tomorrow', time: '4:30 – 8:30 PM', hours: 4, prime: true },
  { label: 'Saturday', time: '10:00 AM – 3:00 PM', hours: 5 },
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
  const clock = [
    [16, 30],
    [7, 0],
    [16, 30],
    [10, 0],
  ][presetIndex] ?? [16, 30]
  start.setHours(clock[0], clock[1], 0, 0)
  const end = new Date(start.getTime() + hours * 60 * 60 * 1000)
  return { startsAt: toLocalIso(start), endsAt: toLocalIso(end) }
}

export function PostShiftPage() {
  const queryClient = useQueryClient()
  const rolesQuery = useQuery({ queryKey: ['shift-roles'], queryFn: getShiftRoles })
  const skillsQuery = useQuery({ queryKey: ['skills'], queryFn: getSkills })
  const ratesQuery = useQuery({ queryKey: ['hourly-rates'], queryFn: getHourlyRates })

  const roleOptions = rolesQuery.data ?? []
  const skillOptions = skillsQuery.data ?? []
  const rateOptions = ratesQuery.data ?? []

  const [shiftRoleId, setShiftRoleId] = useState<number | null>(null)
  const [students, setStudents] = useState(1)
  const [preset, setPreset] = useState(2)
  const [scheduleMode, setScheduleMode] = useState<'preset' | 'custom'>('preset')
  const [customDate, setCustomDate] = useState(todayInputValue)
  const [customStartTime, setCustomStartTime] = useState('16:30')
  const [customEndTime, setCustomEndTime] = useState('20:30')
  const [hourlyRateId, setHourlyRateId] = useState<number | null>(null)
  const [skillIds, setSkillIds] = useState<number[]>([])
  const [radiusKm, setRadiusKm] = useState(2)
  const [skillsReady, setSkillsReady] = useState(false)
  const [shiftId, setShiftId] = useState<number | null>(null)
  const [savedStudentsNeeded, setSavedStudentsNeeded] = useState(1)
  const [published, setPublished] = useState(false)
  const [notice, setNotice] = useState<Notice | null>(null)
  const [saving, setSaving] = useState(false)
  const [publishing, setPublishing] = useState(false)

  const paymentsQuery = useQuery({
    queryKey: paymentKeys.byShift(shiftId ?? 0),
    queryFn: () => getPaymentsByShift(shiftId!),
    enabled: shiftId != null && shiftId > 0 && !published,
  })
  const allSlotsFunded = areAllRequiredSlotsFunded(
    savedStudentsNeeded,
    paymentsQuery.data ?? [],
  )

  useEffect(() => {
    if (shiftRoleId == null && roleOptions.length > 0) {
      const barista = roleOptions.find((item) => item.name.startsWith('Barista')) ?? roleOptions[0]
      setShiftRoleId(barista.id)
    }
  }, [shiftRoleId, roleOptions])

  useEffect(() => {
    if (hourlyRateId == null && rateOptions.length > 0) {
      const recommended = rateOptions.find((item) => item.isRecommended) ?? rateOptions[0]
      setHourlyRateId(recommended.id)
    }
  }, [hourlyRateId, rateOptions])

  useEffect(() => {
    if (!skillsReady && skillOptions.length > 0) {
      setSkillIds(skillOptions.filter((item) => defaultSkillNames.includes(item.name)).map((item) => item.id))
      setSkillsReady(true)
    }
  }, [skillsReady, skillOptions])

  let customHours = 4
  try {
    if (scheduleMode === 'custom' && customDate && customStartTime && customEndTime) {
      customHours = customWindow(customDate, customStartTime, customEndTime).hours
    }
  } catch {
    customHours = 0
  }
  const hours = scheduleMode === 'custom' ? customHours : (presets[preset]?.hours ?? 4)
  const selectedRole = roleOptions.find((item) => item.id === shiftRoleId)
  const selectedRate = rateOptions.find((item) => item.id === hourlyRateId)
  const rateAmount = selectedRate?.amount ?? 0
  const total = hours * rateAmount * students
  const presetLabel = presets[preset]
  const schedulePreviewLabel =
    scheduleMode === 'custom'
      ? formatCustomLabel(customDate, customStartTime, customEndTime)
      : `${presetLabel?.label ?? 'Shift'} (Evening)`
  const schedulePreviewTime =
    scheduleMode === 'custom'
      ? `${formatClockLabel(customStartTime)} – ${formatClockLabel(customEndTime)}`
      : (presetLabel?.time ?? '')
  const selectedRadius = radii.find((item) => item.km === radiusKm) ?? radii[1]
  const listError = rolesQuery.error ?? skillsQuery.error ?? ratesQuery.error

  useEffect(() => {
    if (!notice) return
    const timer = window.setTimeout(() => setNotice(null), 3000)
    return () => window.clearTimeout(timer)
  }, [notice])

  function showNotice(text: string, tone: Notice['tone']) {
    setNotice({ text, tone, id: Date.now() })
  }

  function toggleSkill(id: number) {
    setSkillIds((current) => (current.includes(id) ? current.filter((item) => item !== id) : [...current, id]))
  }

  function resetForm() {
    const barista = roleOptions.find((item) => item.name.startsWith('Barista')) ?? roleOptions[0]
    const recommended = rateOptions.find((item) => item.isRecommended) ?? rateOptions[0]
    setShiftRoleId(barista?.id ?? null)
    setStudents(1)
    setPreset(2)
    setScheduleMode('preset')
    setCustomDate(todayInputValue())
    setCustomStartTime('16:30')
    setCustomEndTime('20:30')
    setHourlyRateId(recommended?.id ?? null)
    setSkillIds(skillOptions.filter((item) => defaultSkillNames.includes(item.name)).map((item) => item.id))
    setRadiusKm(2)
    setShiftId(null)
    setSavedStudentsNeeded(1)
    setPublished(false)
    setNotice(null)
  }

  async function onSaveDraft() {
    if (shiftRoleId == null || hourlyRateId == null || skillIds.length === 0) {
      showNotice('Choose a role, a rate, and at least one skill.', 'error')
      return
    }
    setSaving(true)
    try {
      const window =
        scheduleMode === 'custom'
          ? customWindow(customDate, customStartTime, customEndTime)
          : shiftWindow(preset, hours)
      const saved = await saveShiftDraft({
        shiftRoleId,
        studentsNeeded: students,
        floorStation,
        startsAt: window.startsAt,
        endsAt: window.endsAt,
        isUrgent: false,
        hourlyRateId,
        skillIds,
        radiusKm,
      })
      setShiftId(saved.id)
      setSavedStudentsNeeded(students)
      setPublished(false)
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(saved.id) })
      showNotice('Draft saved. Fund every student slot before publishing.', 'success')
    } catch (error) {
      showNotice(error instanceof Error ? error.message : readApiError(error), 'error')
    } finally {
      setSaving(false)
    }
  }

  async function onPublish() {
    if (shiftId == null) {
      showNotice('Save the draft first.', 'error')
      return
    }
    if (!allSlotsFunded) {
      showNotice(
        'Cannot publish yet. Every student slot must have a funded payment confirmed by the server.',
        'error',
      )
      return
    }
    setPublishing(true)
    try {
      await publishShift(shiftId)
      setPublished(true)
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(shiftId) })
      await queryClient.invalidateQueries({ queryKey: ['employer-shifts'] })
      showNotice('Shift published.', 'success')
    } catch (error) {
      const slots = readPublishConflictSlots(error)
      const message = readApiError(error)
      showNotice(
        isApiConflictError(error) && slots.length > 0
          ? `${message} Unfunded slots: ${slots.join(', ')}.`
          : message,
        'error',
      )
      await queryClient.invalidateQueries({ queryKey: paymentKeys.byShift(shiftId) })
    } finally {
      setPublishing(false)
    }
  }

  return (
    <div className="font-sans text-slate-900">
      <main className="mx-auto max-w-[1440px] px-4 py-5 lg:px-6">
        <div>
          <h1 className="text-3xl font-extrabold tracking-tight">Post a Student Shift</h1>
          <p className="mt-2 max-w-3xl text-sm font-medium text-slate-500">
            Create an academic clash-free shift opening for verified college scholars in Jhamsikhel & Patan in under 2 minutes.
          </p>
        </div>

        {listError && <p className="mt-4 text-sm font-semibold text-rose-600">{readApiError(listError)}</p>}

        <div className="mt-5 grid items-start gap-5 xl:grid-cols-[minmax(0,1fr)_340px]">
          <div className="space-y-5">
            <Section number="1" title="Shift Role & Workstation" aside="Karma Coffee · Jhamsikhel">
              <p className="text-xs font-semibold text-slate-500">Select Role Preset</p>
              <div className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                {roleOptions.map((item, index) => (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => setShiftRoleId(item.id)}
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
                      className="cursor-pointer flex h-8 w-8 items-center justify-center rounded-lg border border-slate-200 bg-white text-lg font-bold text-slate-600"
                    >
                      −
                    </button>
                    <span className="text-sm font-bold">{students} scholar{students === 1 ? '' : 's'}</span>
                    <button
                      type="button"
                      onClick={() => setStudents((count) => Math.min(20, count + 1))}
                      className="cursor-pointer flex h-8 w-8 items-center justify-center rounded-lg bg-brand-600 text-lg font-bold text-white"
                    >
                      +
                    </button>
                  </div>
                </label>
                <label className="block">
                  <span className="text-xs font-semibold text-slate-500">Floor & Station</span>
                  <div className="mt-2 rounded-2xl border border-slate-200 bg-slate-50 px-3 py-3">
                    <p className="text-sm font-bold">{floorStation}</p>
                    <p className="text-xs font-medium text-slate-400">Karma Jhamsikhel (Ward 3) · 0.8km Pulchowk</p>
                  </div>
                </label>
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
                      setScheduleMode('preset')
                    }}
                    className={`cursor-pointer rounded-2xl border px-3 py-3 text-left ${
                      scheduleMode === 'preset' && preset === index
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
                      }}
                      onFocus={() => setScheduleMode('custom')}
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
                      }}
                      onFocus={() => setScheduleMode('custom')}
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
                      }}
                      onFocus={() => setScheduleMode('custom')}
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
                      {hours} hrs × ₹ {rateAmount}/hr × {students} scholar{students === 1 ? '' : 's'}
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
                  <p className="mt-1 text-sm font-medium text-slate-600">{selectedRadius.zones}</p>
                </div>
                <select
                  value={radiusKm}
                  onChange={(event) => setRadiusKm(Number(event.target.value))}
                  className="cursor-pointer rounded-full border border-slate-200 bg-white px-3 py-1 text-xs font-bold text-slate-600 outline-none"
                >
                  {radii.map((item) => (
                    <option key={item.km} value={item.km}>
                      {item.label}
                    </option>
                  ))}
                </select>
              </div>
            </Section>

            {shiftId != null && !published && (
              <DraftShiftPaymentsPanel
                shiftId={shiftId}
                studentsNeeded={savedStudentsNeeded}
                isDraft
                onNotice={showNotice}
              />
            )}

            <div className="flex flex-wrap items-center gap-3 pt-1">
              <button
                type="button"
                onClick={onPublish}
                disabled={publishing || saving || shiftId == null || published || !allSlotsFunded}
                className="cursor-pointer rounded-xl bg-brand-600 px-5 py-3 text-sm font-extrabold text-white shadow-sm disabled:cursor-not-allowed disabled:opacity-60"
                title={
                  shiftId == null
                    ? 'Save the draft first.'
                    : !allSlotsFunded
                      ? 'Fund every student slot before publishing.'
                      : undefined
                }
              >
                {publishing ? 'Publishing…' : 'Publish Shift & Secure Escrow →'}
              </button>
              <button
                type="button"
                onClick={onSaveDraft}
                disabled={saving || published}
                className="cursor-pointer rounded-xl border border-slate-200 bg-white px-5 py-3 text-sm font-bold text-slate-800 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {saving ? 'Saving…' : 'Save Draft'}
              </button>
              <button type="button" onClick={resetForm} className="cursor-pointer px-3 py-3 text-sm font-semibold text-slate-500">
                Discard Changes
              </button>
            </div>
            <p className="text-xs font-medium text-slate-500">
              Save the draft, fund every student slot (server Funded + PaidAt), then publish. Checkout
              alone does not unlock publish — the backend enforces the funding gate.
            </p>
          </div>

          <aside className="space-y-4">
            <article className="rounded-3xl border border-slate-200 bg-white p-4 shadow-sm">
              <div className="text-right text-[11px] font-bold uppercase tracking-wide">
                <span className="text-emerald-600">Instant Escrow Ready</span>
              </div>
              <div className="mt-4 flex items-start justify-between gap-3">
                <div className="flex items-center gap-3">
                  <span className="flex h-11 w-11 items-center justify-center rounded-2xl bg-brand-600 text-sm font-extrabold text-white">KC</span>
                  <div>
                    <p className="text-sm font-extrabold">Karma Coffee Roasters</p>
                    <p className="text-xs font-medium text-slate-500">Jhamsikhel, Ward 3 · 0.8km away</p>
                  </div>
                </div>
              </div>
              <h2 className="mt-4 text-xl font-extrabold tracking-tight">{selectedRole?.name ?? 'Select a role'}</h2>
              <p className="mt-1 text-2xl font-extrabold text-brand-700">
                ₹ {total.toLocaleString('en-IN')}{' '}
                <span className="text-sm font-semibold text-slate-400">(₹ {rateAmount}/hr × {hours}hrs)</span>
              </p>
              <div className="mt-4 grid grid-cols-2 gap-3 text-sm">
                <div>
                  <p className="text-[11px] font-bold uppercase text-slate-400">Shift Window</p>
                  <p className="mt-1 font-bold">{schedulePreviewLabel}</p>
                  <p className="font-semibold text-slate-600">{schedulePreviewTime}</p>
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
      </main>

      <footer className="mt-8 border-t border-slate-200 bg-white">
        <div className="mx-auto grid max-w-[1440px] gap-8 px-4 py-8 sm:grid-cols-2 lg:grid-cols-4 lg:px-6">
          <div>
            <div className="flex items-center gap-2">
              <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-brand-600 text-xs font-extrabold text-white">EM</span>
              <span className="font-extrabold">EarnMate</span>
            </div>
            <p className="mt-3 text-xs font-medium leading-5 text-slate-500">
              Bridging Kathmandu Valley’s collegiate scholars (+2, TU, KU, Pokhara Uni) with verified local employers.
            </p>
          </div>
          <FooterColumn
            title="Merchant Operations"
            items={['Post Daily Micro-Shift', 'Roster & Attendance Clock', 'Escrow Payout Settlement', 'Merchant Desk (Lalitpur Hub)']}
          />
          <FooterColumn
            title="Legal & Tax Compliance"
            items={['PAN / VAT Registration Sync', 'India Labor Act 2074 Standards', 'Max 20hr/Week Student Guarantee', 'TDS & Automated Tax Invoicing']}
          />
          <FooterColumn
            title="Valley Coverage Zones"
            items={['Jhamsikhel', 'Pulchowk', 'Baneshwor', 'Thamel', 'Kirtipur', 'Patan Durbar', 'Bhaktapur Core']}
          />
        </div>
        <div className="border-t border-slate-100">
          <div className="mx-auto flex max-w-[1440px] flex-wrap items-center justify-between gap-3 px-4 py-3 text-[11px] font-medium text-slate-400 lg:px-6">
            <p>© 2026 EarnMate. Registered with Government of India Ministry of Industry, Commerce & Supplies.</p>
            <p>Privacy Policy · Employer Terms · Help Center</p>
          </div>
        </div>
      </footer>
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
          <span className="flex h-7 w-7 items-center justify-center rounded-full bg-brand-600 text-xs font-bold text-white">{number}</span>
          {title}
        </h2>
        {aside && <p className="text-xs font-semibold text-slate-500">{aside}</p>}
      </div>
      {children}
    </section>
  )
}

function FooterColumn({ title, items }: { title: string; items: string[] }) {
  return (
    <div>
      <h3 className="text-sm font-extrabold">{title}</h3>
      <ul className="mt-3 space-y-1.5 text-xs font-medium text-slate-500">
        {items.map((item) => (
          <li key={item}>{item}</li>
        ))}
      </ul>
    </div>
  )
}
