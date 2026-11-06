import { useEffect, useState, type ReactNode } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { readApiError } from '../../../services/authService'
import { getHourlyRates, getShift, getShiftRoles, getSkills, publishShift, updateShift } from '../../../services/shiftService'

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
  return { startsAt: start.toISOString(), endsAt: end.toISOString() }
}

function matchingPreset(startsAt: string, endsAt: string) {
  const start = new Date(startsAt)
  const hours = (new Date(endsAt).getTime() - start.getTime()) / (60 * 60 * 1000)
  return presets.findIndex((item, index) => {
    const clock = presetClocks[index]
    return clock[0] === start.getHours() && clock[1] === start.getMinutes() && Math.abs(item.hours - hours) < 0.2
  })
}

function formatSavedWindow(startsAt: string, endsAt: string) {
  const start = new Date(startsAt)
  const end = new Date(endsAt)
  const time = new Intl.DateTimeFormat('en-IN', { hour: 'numeric', minute: '2-digit' })
  return {
    label: start.toLocaleDateString('en-IN', { day: 'numeric', month: 'short' }),
    time: `${time.format(start)} – ${time.format(end)}`,
    hours: Math.max((end.getTime() - start.getTime()) / (60 * 60 * 1000), 0),
  }
}

export function EditShiftPage() {
  const { shiftId: shiftIdParam } = useParams()
  const shiftId = Number(shiftIdParam)
  const navigate = useNavigate()
  const validId = Number.isInteger(shiftId) && shiftId > 0

  const shiftQuery = useQuery({
    queryKey: ['employer-shift', shiftId],
    queryFn: () => getShift(shiftId),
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
    setShiftRoleId(shift.shiftRoleId)
    setCustomRoleName(shift.customRoleName ?? '')
    setStudents(shift.studentsNeeded)
    setPreset(matched >= 0 ? matched : 2)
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

  const savedLabel = savedWindow.startsAt ? formatSavedWindow(savedWindow.startsAt, savedWindow.endsAt) : null
  const hours = presetTouched ? (presets[preset]?.hours ?? 4) : (savedLabel?.hours ?? presets[preset]?.hours ?? 4)
  const selectedRole = roleOptions.find((item) => item.id === shiftRoleId)
  const selectedRate = rateOptions.find((item) => item.id === hourlyRateId)
  const rateAmount = selectedRate?.amount ?? shift?.hourlyRateAmount ?? 0
  const total = hours * rateAmount * students
  const windowLabel = presetTouched ? presets[preset] : savedLabel ?? presets[preset]
  const loadError = shiftQuery.error ?? rolesQuery.error ?? skillsQuery.error ?? ratesQuery.error
  const loading = validId && !ready && !loadError

  const editable = status !== 'Published'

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
    const timing = presetTouched ? shiftWindow(preset, hours) : savedWindow
    setUpdating(true)
    try {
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
      setSavedWindow(timing)
      setPresetTouched(false)
      setCanPublish(status !== 'Published')
      showNotice('Shift updated.', 'success')
    } catch (error) {
      showNotice(readApiError(error), 'error')
    } finally {
      setUpdating(false)
    }
  }

  async function onPublish() {
    if (!canPublish) return
    setPublishing(true)
    try {
      await publishShift(shiftId)
      setStatus('Published')
      setCanPublish(false)
      showNotice('Shift published.', 'success')
    } catch (error) {
      showNotice(readApiError(error), 'error')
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
                      }}
                      className={`cursor-pointer rounded-2xl border px-3 py-3 text-left ${
                        preset === index && (presetTouched || matchingPreset(savedWindow.startsAt, savedWindow.endsAt) === index)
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
                  disabled={!editable || !canPublish || publishing || updating}
                  className="cursor-pointer rounded-xl border border-brand-600 bg-white px-5 py-3 text-sm font-extrabold text-brand-700 shadow-sm disabled:cursor-not-allowed disabled:opacity-60"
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
