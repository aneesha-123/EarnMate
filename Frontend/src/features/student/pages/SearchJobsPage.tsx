import { useState, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { useMutation, useQuery } from '@tanstack/react-query'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { getBusinessCategories, getHubs, readApiError } from '../../../services/authService'
import { getShiftList } from '../../../services/shiftService'
import { applyToShift, getMyProfile } from '../../../services/studentService'

const windows = [
  { id: 'gap', title: 'Anytime Routine Gap', time: '6:30 – 8:30 PM' },
  { id: 'evening', title: 'Late Afternoon / Evening', time: '4:00 – 8:30 PM' },
  { id: 'weekend', title: 'Weekend Only', time: 'Sat & Sun Cycle' },
]
const radii = ['< 1km Cycle', '2–5km Cycle', 'Valley Wide']
const pageSize = 5

function formatWhen(value: string) {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return value
  return date.toLocaleString(undefined, {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  })
}

export function SearchJobsPage() {
  const profileQuery = useQuery({
    queryKey: ['student-profile'],
    queryFn: getMyProfile,
  })
  const categoriesQuery = useQuery({ queryKey: ['business-categories'], queryFn: getBusinessCategories })
  const hubsQuery = useQuery({ queryKey: ['hubs'], queryFn: getHubs })
  const [keyword, setKeyword] = useState('')
  const [appliedKeyword, setAppliedKeyword] = useState('')
  const [windowId, setWindowId] = useState('')
  const [radius, setRadius] = useState('2–5km Cycle')
  const [hubId, setHubId] = useState<number | null>(null)
  const [categoryId, setCategoryId] = useState<number | null>(null)
  const [maxRate, setMaxRate] = useState(650)
  const [page, setPage] = useState(1)
  const [appliedIds, setAppliedIds] = useState<number[]>([])
  const [notice, setNotice] = useState('')

  const apply = useMutation({
    mutationFn: (shiftId: number) => applyToShift(shiftId),
    onSuccess: (result) => {
      setAppliedIds((current) => (current.includes(result.shiftId) ? current : [...current, result.shiftId]))
      setNotice('Application sent. The shop can review it.')
    },
    onError: (error, shiftId) => {
      const message = readApiError(error)
      if (message.toLowerCase().includes('already applied')) {
        setAppliedIds((current) => (current.includes(shiftId) ? current : [...current, shiftId]))
      }
      setNotice(message)
    },
  })

  const listQuery = useQuery({
    queryKey: ['shift-list', appliedKeyword, hubId, categoryId, maxRate, windowId, page],
    queryFn: () =>
      getShiftList({
        keyword: appliedKeyword || undefined,
        hubId: hubId ?? undefined,
        businessCategoryId: categoryId ?? undefined,
        minRate: 300,
        maxRate,
        window: windowId || undefined,
        page,
        pageSize,
      }),
  })

  const shifts = listQuery.data?.items ?? []
  const total = listQuery.data?.totalCount ?? 0
  const pageCount = Math.max(1, Math.ceil(total / pageSize))

  function chooseWindow(id: string) {
    setWindowId(id)
    setPage(1)
  }

  function chooseCategory(id: number) {
    setCategoryId((current) => (current === id ? null : id))
    setPage(1)
  }

  function clearAll() {
    setKeyword('')
    setAppliedKeyword('')
    setWindowId('')
    setRadius('2–5km Cycle')
    setHubId(null)
    setCategoryId(null)
    setMaxRate(650)
    setPage(1)
  }

  return (
    <div className="min-h-screen bg-[#f6f7fb] font-sans text-slate-900">
      <AppHeader name={profileQuery.data?.fullName} />

      <main className="mx-auto max-w-[1440px] px-4 py-6 lg:px-6">
        <h1 className="max-w-3xl text-4xl font-extrabold tracking-tight text-slate-900">
          Find Flexible, <span className="text-brand-600">Clash-Free</span> Student Jobs
        </h1>
        <p className="mt-2 max-w-3xl text-sm font-medium text-slate-500">
          Search verified hourly shifts, evening slots, and paid internships precision-matched with your Pulchowk and TU Kathmandu Valley lecture calendar.
        </p>

        <form
          className="mt-5 flex flex-col gap-3 rounded-2xl border border-slate-200 bg-white p-3 shadow-sm lg:flex-row lg:items-center"
          onSubmit={(event) => {
            event.preventDefault()
            setAppliedKeyword(keyword.trim())
            setPage(1)
          }}
        >
          <label className="min-w-0 flex-1">
            <span className="px-2 text-[10px] font-bold uppercase tracking-wide text-slate-400">Role or keyword</span>
            <input
              value={keyword}
              onChange={(event) => setKeyword(event.target.value)}
              placeholder="Barista, QA Tester, Cashier"
              className="w-full bg-transparent px-2 py-1 text-sm font-semibold text-slate-800 outline-none placeholder:font-medium placeholder:text-slate-400"
            />
          </label>
          <label className="min-w-0 lg:w-56 lg:border-l lg:border-slate-200 lg:pl-3">
            <span className="px-2 text-[10px] font-bold uppercase tracking-wide text-slate-400">Proximity zone</span>
            <select
              value={hubId ?? ''}
              onChange={(event) => {
                setHubId(event.target.value ? Number(event.target.value) : null)
                setPage(1)
              }}
              className="block w-full cursor-pointer bg-transparent px-2 py-1 text-sm font-semibold text-slate-800 outline-none"
            >
              <option value="">All hubs</option>
              {(hubsQuery.data ?? []).map((hub) => (
                <option key={hub.id} value={hub.id}>
                  {hub.name}
                </option>
              ))}
            </select>
          </label>
          <label className="min-w-0 lg:w-56 lg:border-l lg:border-slate-200 lg:pl-3">
            <span className="px-2 text-[10px] font-bold uppercase tracking-wide text-slate-400">Shift model</span>
            <span className="block px-2 py-1 text-sm font-semibold text-slate-800">
              {windows.find((item) => item.id === windowId)?.title ?? 'All Flexible Formats'}
            </span>
          </label>
          <button type="submit" className="cursor-pointer rounded-xl bg-brand-600 px-5 py-3 text-sm font-bold text-white">
            Find Shifts
          </button>
        </form>

        <div className="mt-6 grid items-start gap-5 xl:grid-cols-[300px_minmax(0,1fr)]">
          <aside className="space-y-4">
            <section className="rounded-2xl border border-brand-100 bg-white p-4 shadow-sm">
              <h2 className="text-sm font-extrabold text-brand-700">Zero-Clash Algorithm</h2>
              <p className="mt-2 text-xs font-medium leading-5 text-slate-500">
                Shifts below stay outside your registered 10:00 AM – 3:30 PM Pulchowk lecture slots. Includes the Nov 24 exam pause.
              </p>
              <div className="mt-3 flex flex-wrap gap-2 text-[11px] font-bold">
                <span className="rounded-full bg-slate-100 px-2.5 py-1 text-slate-600">Upcoming TU Exams: Nov 24</span>
                <span className="rounded-full bg-emerald-50 px-2.5 py-1 text-emerald-700">Exam Pause Honored</span>
              </div>
            </section>

            <FilterCard title="Shift Window" action="Reset" onAction={() => chooseWindow('')}>
              <div className="space-y-2">
                {windows.map((item) => (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => chooseWindow(item.id)}
                    className={`flex w-full cursor-pointer items-center justify-between rounded-xl border px-3 py-2 text-left ${
                      windowId === item.id ? 'border-brand-200 bg-brand-50' : 'border-slate-200 bg-white'
                    }`}
                  >
                    <span className="text-xs font-bold text-slate-800">{item.title}</span>
                    <span className="text-[11px] font-semibold text-slate-500">{item.time}</span>
                  </button>
                ))}
              </div>
            </FilterCard>

            <FilterCard title="Hourly Rate Range">
              <p className="text-sm font-extrabold text-brand-700">NPR 300 – {maxRate}/hr</p>
              <input
                type="range"
                min={300}
                max={800}
                value={maxRate}
                onChange={(event) => {
                  setMaxRate(Number(event.target.value))
                  setPage(1)
                }}
                className="mt-3 w-full accent-brand-600"
              />
              <div className="mt-1 flex justify-between text-[11px] font-semibold text-slate-400">
                <span>NPR 200/hr min</span>
                <span>Avg NPR 450/hr</span>
                <span>NPR 800/hr</span>
              </div>
            </FilterCard>

            <FilterCard title="Transit Radius">
              <div className="flex flex-wrap gap-2">
                {radii.map((item) => (
                  <button
                    key={item}
                    type="button"
                    onClick={() => setRadius(item)}
                    className={`cursor-pointer rounded-full border px-3 py-1.5 text-xs font-semibold ${
                      radius === item ? 'border-brand-200 bg-brand-50 text-brand-700' : 'border-slate-200 text-slate-600'
                    }`}
                  >
                    {item}
                  </button>
                ))}
              </div>
            </FilterCard>

            <FilterCard title="Employer Category">
              <div className="space-y-2">
                {(categoriesQuery.data ?? []).map((item) => (
                  <label key={item.id} className="flex cursor-pointer items-center gap-2 text-xs font-semibold text-slate-700">
                    <input
                      type="checkbox"
                      checked={categoryId === item.id}
                      onChange={() => chooseCategory(item.id)}
                      className="accent-brand-600"
                    />
                    {item.name}
                  </label>
                ))}
              </div>
            </FilterCard>

            <section className="rounded-2xl border border-brand-100 bg-brand-50 p-4">
              <h2 className="text-sm font-extrabold text-brand-700">Kathmandu Student Labor Protocol</h2>
              <p className="mt-2 text-xs font-medium leading-5 text-brand-700">
                Verified college-gate shifts are funded on escrow. Student deduction, weekly-hour caps, and Friday exam pauses are already applied to the shifts on this page.
              </p>
            </section>
          </aside>

          <section>
            <div className="flex flex-wrap items-end justify-between gap-3">
              <div>
                <h2 className="text-lg font-extrabold">Verified Shift Matches</h2>
                <p className="text-xs font-medium text-slate-500">{total} published shifts match these filters</p>
              </div>
              <button type="button" onClick={clearAll} className="cursor-pointer text-xs font-semibold text-brand-700">
                Clear All
              </button>
            </div>

            <div className="mt-4 space-y-4">
              {notice && <p className="text-sm font-bold text-brand-700">{notice}</p>}
              {listQuery.isPending && <p className="text-sm font-semibold text-slate-500">Loading shifts...</p>}
              {listQuery.isError && <p className="text-sm font-semibold text-rose-600">{readApiError(listQuery.error)}</p>}
              {listQuery.isSuccess && shifts.length === 0 && (
                <p className="rounded-2xl border border-slate-200 bg-white p-8 text-center text-sm font-semibold text-slate-500">
                  No published shifts match these filters.
                </p>
              )}
              {shifts.map((shift) => {
                const skills = shift.skillNames.split(',').map((name) => name.trim()).filter(Boolean)
                const applied = shift.hasApplied || appliedIds.includes(shift.id)
                return (
                  <article key={shift.id} className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div>
                        <div className="flex flex-wrap items-center gap-2">
                          <h3 className="text-lg font-extrabold">{shift.roleName || 'Custom role'}</h3>
                          {shift.isUrgent && (
                            <span className="rounded-full bg-rose-50 px-2 py-0.5 text-[10px] font-bold uppercase text-rose-600">
                              Urgent
                            </span>
                          )}
                        </div>
                        <p className="mt-1 text-sm font-semibold text-slate-500">
                          {shift.businessName} · {shift.hubName}
                        </p>
                      </div>
                      <p className="text-right text-xl font-extrabold text-brand-700">
                        NPR {shift.hourlyRateAmount}
                        <span className="text-sm font-bold text-slate-400">/hr</span>
                      </p>
                    </div>
                    <p className="mt-3 text-sm font-medium text-slate-600">{shift.floorStation}</p>
                    <div className="mt-3 flex flex-wrap gap-2">
                      <span className="rounded-full bg-slate-100 px-2.5 py-1 text-[11px] font-semibold text-slate-600">
                        {formatWhen(shift.startsAt)} – {formatWhen(shift.endsAt)}
                      </span>
                      {shift.escrowAmount != null && (
                        <span className="rounded-full bg-emerald-50 px-2.5 py-1 text-[11px] font-semibold text-emerald-700">
                          Escrow Protected
                        </span>
                      )}
                      {skills.map((skill) => (
                        <span key={skill} className="rounded-full bg-slate-100 px-2.5 py-1 text-[11px] font-semibold text-slate-600">
                          {skill}
                        </span>
                      ))}
                    </div>
                    <div className="mt-4 flex justify-end">
                      <button
                        type="button"
                        disabled={applied || (apply.isPending && apply.variables === shift.id)}
                        onClick={() => apply.mutate(shift.id)}
                        className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
                      >
                        {applied ? 'Applied' : 'Quick Apply'}
                      </button>
                    </div>
                  </article>
                )
              })}
            </div>

            <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-brand-700 px-5 py-4 text-white">
              <div>
                <p className="text-sm font-extrabold">1-Click Fast Student Application Active</p>
                <p className="mt-1 text-xs font-medium text-brand-100">
                  Your verified college ID, class timetable, and escrow profile are attached automatically when you apply.
                </p>
              </div>
              <Link to="/studentProfile" className="cursor-pointer rounded-xl bg-white px-4 py-2 text-sm font-bold text-brand-700">
                View My Verified Profile
              </Link>
            </div>

            <div className="mt-4 flex items-center justify-between text-sm font-semibold text-slate-500">
              <button type="button" onClick={() => setPage((current) => Math.max(1, current - 1))} className="cursor-pointer">
                Previous
              </button>
              <div className="flex items-center gap-2">
                {Array.from({ length: pageCount }, (_, index) => index + 1).map((number) => (
                  <button
                    key={number}
                    type="button"
                    onClick={() => setPage(number)}
                    className={`h-8 w-8 cursor-pointer rounded-full ${page === number ? 'bg-brand-600 text-white' : 'text-slate-600'}`}
                  >
                    {number}
                  </button>
                ))}
              </div>
              <button
                type="button"
                onClick={() => setPage((current) => Math.min(pageCount, current + 1))}
                className="cursor-pointer"
              >
                Next
              </button>
            </div>
          </section>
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
              Verified college-gate shifts for Kathmandu Valley scholars, matched to the lecture calendar.
            </p>
          </div>
          <FooterColumn
            title="Academic Partners"
            items={['Tribhuvan University', 'Kathmandu University', 'Pokhara University Affiliates', 'IOE Pulchowk Campus']}
          />
          <FooterColumn
            title="Scholar Support"
            items={['Help & Support Center', 'Clash-Free Exam Policy', 'Student Work Rights (Nepal)']}
          />
          <FooterColumn
            title="Valley Network"
            items={['Patan & Kathmandu Engineering Hubs', 'New Baneshwor Commerce Zone', 'Kirtipur Academic Corridor', 'Thamel Hospitality Ring']}
          />
        </div>
        <div className="border-t border-slate-100">
          <div className="mx-auto flex max-w-[1440px] flex-wrap items-center justify-between gap-3 px-4 py-3 text-[11px] font-medium text-slate-400 lg:px-6">
            <p>© 2026 EarnMate. Registered student employment and shift exchange.</p>
            <p>Privacy Policy · Terms & Conditions · Kathmandu Valley Hubs</p>
          </div>
        </div>
      </footer>
    </div>
  )
}

function FilterCard({
  title,
  action,
  onAction,
  children,
}: {
  title: string
  action?: string
  onAction?: () => void
  children: ReactNode
}) {
  return (
    <section className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
      <div className="mb-3 flex items-center justify-between">
        <h2 className="text-xs font-extrabold uppercase tracking-wide text-slate-500">{title}</h2>
        {action && (
          <button type="button" onClick={onAction} className="cursor-pointer text-[11px] font-bold text-brand-700">
            {action}
          </button>
        )}
      </div>
      {children}
    </section>
  )
}

function FooterColumn({ title, items }: { title: string; items: string[] }) {
  return (
    <div>
      <h3 className="text-sm font-extrabold">{title}</h3>
      <ul className="mt-3 space-y-2 text-xs font-medium text-slate-500">
        {items.map((item) => (
          <li key={item}>{item}</li>
        ))}
      </ul>
    </div>
  )
}
