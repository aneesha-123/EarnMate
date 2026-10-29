import { useEffect, useState, type ReactNode } from 'react'
import { useQuery } from '@tanstack/react-query'
import { readApiError } from '../../../services/authService'
import {
  getHourlyRates,
  getShiftRoles,
  getSkills,
  publishShift,
  saveShiftDraft,
} from '../../../services/shiftService'

const roleIcons = ['☕', '🧾', '👨‍🍳', '⚡', '📦']
const floorStation = 'Floor Bar & Pour-over'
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

const scholars = [
  { initials: 'ST', name: 'Sujan Thapa', detail: 'IOE Pulchowk (Comp Sci)', meta: '4.9 · 0.6 km', tone: 'bg-violet-100 text-violet-700' },
  { initials: 'SS', name: 'Sneha Shrestha', detail: 'Patan Multiple (BBA)', meta: '5.0 · 1.1 km', tone: 'bg-emerald-100 text-emerald-700' },
  { initials: 'AS', name: 'Aarav Sharma', detail: 'KMC College (BBA)', meta: '4.8 · 1.4 km', tone: 'bg-amber-100 text-amber-700' },
]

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
  return { startsAt: start.toISOString(), endsAt: end.toISOString() }
}

export function PostShiftPage() {
  const rolesQuery = useQuery({ queryKey: ['shift-roles'], queryFn: getShiftRoles })
  const skillsQuery = useQuery({ queryKey: ['skills'], queryFn: getSkills })
  const ratesQuery = useQuery({ queryKey: ['hourly-rates'], queryFn: getHourlyRates })

  const roleOptions = rolesQuery.data ?? []
  const skillOptions = skillsQuery.data ?? []
  const rateOptions = ratesQuery.data ?? []

  const [shiftRoleId, setShiftRoleId] = useState<number | null>(null)
  const [students, setStudents] = useState(1)
  const [preset, setPreset] = useState(2)
  const [urgent, setUrgent] = useState(false)
  const [hourlyRateId, setHourlyRateId] = useState<number | null>(null)
  const [skillIds, setSkillIds] = useState<number[]>([])
  const [skillsReady, setSkillsReady] = useState(false)
  const [shiftId, setShiftId] = useState<number | null>(null)
  const [notice, setNotice] = useState<Notice | null>(null)
  const [saving, setSaving] = useState(false)
  const [publishing, setPublishing] = useState(false)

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

  const hours = presets[preset]?.hours ?? 4
  const selectedRole = roleOptions.find((item) => item.id === shiftRoleId)
  const selectedRate = rateOptions.find((item) => item.id === hourlyRateId)
  const rateAmount = selectedRate?.amount ?? 0
  const total = hours * rateAmount * students
  const presetLabel = presets[preset]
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
    setUrgent(false)
    setHourlyRateId(recommended?.id ?? null)
    setSkillIds(skillOptions.filter((item) => defaultSkillNames.includes(item.name)).map((item) => item.id))
    setShiftId(null)
    setNotice(null)
  }

  async function onSaveDraft() {
    if (shiftRoleId == null || hourlyRateId == null || skillIds.length === 0) {
      showNotice('Choose a role, a rate, and at least one skill.', 'error')
      return
    }
    setSaving(true)
    try {
      const window = shiftWindow(preset, hours)
      const saved = await saveShiftDraft({
        shiftRoleId,
        studentsNeeded: students,
        floorStation,
        startsAt: window.startsAt,
        endsAt: window.endsAt,
        isUrgent: urgent,
        hourlyRateId,
        skillIds,
        radiusKm: 2,
      })
      setShiftId(saved.id)
      showNotice('Updated Successfully', 'success')
    } catch (error) {
      showNotice(readApiError(error), 'error')
    } finally {
      setSaving(false)
    }
  }

  async function onPublish() {
    if (shiftId == null) {
      showNotice('Save the draft first.', 'error')
      return
    }
    setPublishing(true)
    try {
      await publishShift(shiftId)
      showNotice('Updated Successfully', 'success')
    } catch (error) {
      showNotice(readApiError(error), 'error')
    } finally {
      setPublishing(false)
    }
  }

  return (
    <div className="font-sans text-slate-900">
      <main className="mx-auto max-w-[1440px] px-4 py-5 lg:px-6">
        <p className="text-xs font-medium text-slate-400">
          Shop Portal <span className="px-1">/</span> Shifts <span className="px-1">/</span>
          <span className="text-slate-600"> Post a New Shift</span>
        </p>

        <div className="mt-3">
          <div className="flex flex-wrap items-center gap-3">
            <h1 className="text-3xl font-extrabold tracking-tight">Post a Student Shift</h1>
            <span className="rounded-full bg-violet-100 px-3 py-1 text-xs font-bold text-violet-700">
              24+ Scholars Active Near Pulchowk & Patan
            </span>
          </div>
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
                <button
                  type="button"
                  className="cursor-pointer rounded-2xl border border-dashed border-slate-300 px-3 py-3 text-left text-sm font-bold text-slate-500"
                >
                  + Custom Role
                </button>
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

            <Section
              number="2"
              title="Zero-Clash Schedule"
              aside={<span className="font-semibold text-emerald-600">Safe Timetable Sync</span>}
            >
              <p className="text-xs font-semibold text-slate-500">Quick Timing Presets</p>
              <div className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                {presets.map((item, index) => (
                  <button
                    key={`${item.label}-${item.time}`}
                    type="button"
                    onClick={() => setPreset(index)}
                    className={`cursor-pointer rounded-2xl border px-3 py-3 text-left ${
                      preset === index ? 'border-brand-300 bg-brand-50' : 'border-slate-200 bg-white'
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

              <div className="mt-4 rounded-2xl border border-emerald-100 bg-emerald-50/70 p-4">
                <p className="text-sm font-extrabold text-emerald-700">100% Conflict-Free Academic Window</p>
                <p className="mt-1 text-sm font-medium text-emerald-800/80">
                  This {presetLabel?.time} window guarantees zero lecture clashes for B.E. Pulchowk Campus, Patan Multiple, and Apex College scholars in Ward 3.
                </p>
              </div>

              <label className="mt-4 flex cursor-pointer items-start gap-3 rounded-2xl border border-slate-200 px-4 py-3">
                <input
                  type="checkbox"
                  checked={urgent}
                  onChange={(event) => setUrgent(event.target.checked)}
                  className="mt-1 h-4 w-4 accent-brand-600"
                />
                <span>
                  <span className="block text-sm font-bold">Broadcast as Urgent Shift</span>
                  <span className="mt-0.5 block text-xs font-medium text-slate-500">
                    + NPR 50/hr instant cash incentive for quick student response (&lt;15 mins)
                  </span>
                </span>
              </label>
            </Section>

            <Section number="3" title="Compensation & Escrow Deposit" aside="Vault Balance: NPR 48,500">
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
                    NPR {item.amount}/hr{item.isRecommended ? ' (Recommended)' : ''}
                  </button>
                ))}
              </div>
              <p className="mt-3 text-xs font-semibold text-emerald-600">Nepal Labor 2074 Compliant (Min NPR 180/hr)</p>

              <div className="mt-4 rounded-2xl bg-slate-50 px-4 py-4">
                <div className="flex items-end justify-between gap-3">
                  <div>
                    <p className="text-xs font-semibold text-slate-500">Formula Breakdown</p>
                    <p className="mt-1 text-sm font-bold text-slate-700">
                      {hours} hrs × NPR {rateAmount}/hr × {students} scholar{students === 1 ? '' : 's'}
                    </p>
                  </div>
                  <div className="text-right">
                    <p className="text-xs font-semibold text-slate-500">Total Shift Escrow Commitment</p>
                    <p className="text-2xl font-extrabold text-brand-700">NPR {total.toLocaleString('en-NP')}</p>
                  </div>
                </div>
                <p className="mt-3 text-xs font-medium text-slate-500">
                  Secured via Nepal National Clearinghouse Escrow. Transferred instantly upon shift sign-off.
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
                  <p className="mt-1 text-sm font-medium text-slate-600">Pulchowk, Patan Dhoka, Sanepa & Kupondole campus zones</p>
                </div>
                <span className="rounded-full border border-slate-200 px-3 py-1 text-xs font-bold text-slate-600">&lt; 2.0 km</span>
              </div>
            </Section>

            <div className="flex flex-wrap items-center gap-3 pt-1">
              <button
                type="button"
                onClick={onPublish}
                disabled={publishing}
                className="cursor-pointer rounded-xl bg-brand-600 px-5 py-3 text-sm font-extrabold text-white shadow-sm disabled:cursor-not-allowed disabled:opacity-60"
              >
                {publishing ? 'Publishing…' : 'Publish Shift & Secure Escrow →'}
              </button>
              <button
                type="button"
                onClick={onSaveDraft}
                disabled={saving}
                className="cursor-pointer rounded-xl border border-slate-200 bg-white px-5 py-3 text-sm font-bold text-slate-800 disabled:cursor-not-allowed disabled:opacity-60"
              >
                {saving ? 'Saving…' : 'Save Draft'}
              </button>
              <button type="button" onClick={resetForm} className="cursor-pointer px-3 py-3 text-sm font-semibold text-slate-500">
                Discard Changes
              </button>
            </div>
          </div>

          <aside className="space-y-4">
            <article className="rounded-3xl border border-slate-200 bg-white p-4 shadow-sm">
              <div className="flex items-center justify-between text-[11px] font-bold uppercase tracking-wide text-slate-400">
                <span>Live Student Feed Preview</span>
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
                <span className="rounded-full bg-violet-100 px-2 py-1 text-[10px] font-bold text-violet-700">Micro-Shift</span>
              </div>
              <h2 className="mt-4 text-xl font-extrabold tracking-tight">{selectedRole?.name ?? 'Select a role'}</h2>
              <p className="mt-1 text-2xl font-extrabold text-brand-700">
                NPR {total.toLocaleString('en-NP')}{' '}
                <span className="text-sm font-semibold text-slate-400">(NPR {rateAmount}/hr × {hours}hrs)</span>
              </p>
              <div className="mt-4 grid grid-cols-2 gap-3 text-sm">
                <div>
                  <p className="text-[11px] font-bold uppercase text-slate-400">Shift Window</p>
                  <p className="mt-1 font-bold">{presetLabel?.label} (Evening)</p>
                  <p className="font-semibold text-slate-600">{presetLabel?.time}</p>
                </div>
                <div>
                  <p className="text-[11px] font-bold uppercase text-slate-400">Escrow Guarantee</p>
                  <p className="mt-1 font-bold text-emerald-600">Locked in Escrow</p>
                </div>
              </div>
              <p className="mt-4 rounded-xl bg-emerald-50 px-3 py-2 text-xs font-bold text-emerald-700">
                Zero TU/KU College Exam & Class Clashes Verified
              </p>
              <button type="button" className="mt-4 w-full cursor-pointer rounded-xl bg-brand-700 py-3 text-sm font-extrabold text-white">
                Instant Apply via StudentID (+2/TU)
              </button>
            </article>

            <article className="rounded-3xl border border-slate-200 bg-white p-4 shadow-sm">
              <div className="flex items-center justify-between">
                <h2 className="text-sm font-extrabold">Matching Scholars Available Now</h2>
                <span className="rounded-full bg-emerald-50 px-2 py-1 text-[11px] font-bold text-emerald-700">18 Ready</span>
              </div>
              <p className="mt-2 text-xs font-medium text-slate-500">
                Scholars within 1.5km of Jhamsikhel with verified barista training and no afternoon college classes.
              </p>
              <ul className="mt-4 space-y-3">
                {scholars.map((scholar) => (
                  <li key={scholar.name} className="flex items-center justify-between gap-3">
                    <div className="flex items-center gap-3">
                      <span className={`flex h-9 w-9 items-center justify-center rounded-full text-xs font-extrabold ${scholar.tone}`}>
                        {scholar.initials}
                      </span>
                      <div>
                        <p className="text-sm font-bold">
                          {scholar.name} <span className="text-amber-500">★</span> {scholar.meta.split(' · ')[0]}
                        </p>
                        <p className="text-xs font-medium text-slate-500">
                          {scholar.detail} · {scholar.meta.split(' · ')[1]}
                        </p>
                      </div>
                    </div>
                    <span className="text-xs font-bold text-emerald-600">Available</span>
                  </li>
                ))}
              </ul>
              <p className="mt-4 text-xs font-medium text-slate-400">Avg. Acceptance Velocity: ~12 minutes</p>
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
            items={['PAN / VAT Registration Sync', 'Nepal Labor Act 2074 Standards', 'Max 20hr/Week Student Guarantee', 'TDS & Automated Tax Invoicing']}
          />
          <FooterColumn
            title="Valley Coverage Zones"
            items={['Jhamsikhel', 'Pulchowk', 'Baneshwor', 'Thamel', 'Kirtipur', 'Patan Durbar', 'Bhaktapur Core']}
          />
        </div>
        <div className="border-t border-slate-100">
          <div className="mx-auto flex max-w-[1440px] flex-wrap items-center justify-between gap-3 px-4 py-3 text-[11px] font-medium text-slate-400 lg:px-6">
            <p>© 2026 EarnMate. Registered with Government of Nepal Ministry of Industry, Commerce & Supplies.</p>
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
