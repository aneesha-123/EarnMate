import { Link } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { readApiError } from '../../../services/authService'
import { getMyEmployerProfile } from '../../../services/employerService'
import { getMyShifts } from '../../../services/shiftService'
import { formatShiftDateTime } from '../../../utils/shiftSchedule'

const quickLinks = [
  {
    to: '/employer/post-shift',
    title: 'Post a shift',
    description: 'Create a draft or publish a new campus shift.',
    accent: 'from-teal-500 to-emerald-500',
    chip: 'bg-teal-100 text-teal-800',
    card: 'border-teal-200/80 bg-gradient-to-br from-white via-teal-50 to-emerald-50',
  },
  {
    to: '/employer/shifts',
    title: 'My shifts',
    description: 'Review saved and published openings.',
    accent: 'from-sky-500 to-cyan-500',
    chip: 'bg-sky-100 text-sky-800',
    card: 'border-sky-200/80 bg-gradient-to-br from-white via-sky-50 to-cyan-50',
  },
  {
    to: '/employer/candidates',
    title: 'Candidates',
    description: 'Shortlist applicants and send offers.',
    accent: 'from-amber-500 to-orange-400',
    chip: 'bg-amber-100 text-amber-900',
    card: 'border-amber-200/80 bg-gradient-to-br from-white via-amber-50 to-orange-50',
  },
  {
    to: '/employer/roster',
    title: 'Manage roster',
    description: 'Attendance, QR, and payout release.',
    accent: 'from-rose-400 to-pink-500',
    chip: 'bg-rose-100 text-rose-800',
    card: 'border-rose-200/80 bg-gradient-to-br from-white via-rose-50 to-pink-50',
  },
] as const

export function EmployerDashboardPage() {
  const profileQuery = useQuery({
    queryKey: ['employer-profile'],
    queryFn: getMyEmployerProfile,
  })
  const shiftsQuery = useQuery({
    queryKey: ['employer-shifts'],
    queryFn: getMyShifts,
  })

  const profile = profileQuery.data
  const shifts = Array.isArray(shiftsQuery.data) ? shiftsQuery.data : []
  const published = shifts.filter((shift) => shift.status === 'Published').length
  const drafts = shifts.length - published
  const upcoming = [...shifts]
    .filter((shift) => new Date(shift.startsAt).getTime() >= Date.now() - 12 * 60 * 60 * 1000)
    .sort((a, b) => new Date(a.startsAt).getTime() - new Date(b.startsAt).getTime())
    .slice(0, 5)

  return (
    <div className="min-h-[calc(100vh-4rem)] bg-[linear-gradient(165deg,#e8f8f4_0%,#eff6ff_45%,#fff7ed_100%)]">
      <main className="mx-auto max-w-[1440px] px-4 py-5 lg:px-6">
        <section className="overflow-hidden rounded-[2rem] border border-teal-200/70 bg-gradient-to-br from-teal-700 via-brand-600 to-sky-600 px-6 py-7 text-white shadow-lg shadow-teal-200/50 sm:px-8">
          <p className="text-xs font-bold uppercase tracking-[0.16em] text-teal-100">Employer dashboard</p>
          <h1 className="mt-2 text-3xl font-extrabold tracking-tight sm:text-4xl">
            {profile?.businessName ? profile.businessName : 'Dashboard'}
          </h1>
          <p className="mt-2 max-w-xl text-sm font-medium text-teal-50/95">
            {profile?.ownerName
              ? `Welcome back, ${profile.ownerName}. Manage shifts, candidates, and roster from here.`
              : 'Manage shifts, candidates, and roster from here.'}
          </p>
        </section>

        {(profileQuery.isError || shiftsQuery.isError) && (
          <p className="mt-4 text-sm font-semibold text-rose-600">
            {readApiError(profileQuery.error ?? shiftsQuery.error)}
          </p>
        )}

        <section className="mt-6 grid gap-3 sm:grid-cols-3">
          <StatCard
            label="Total shifts"
            value={shifts.length}
            loading={shiftsQuery.isPending}
            tone="bg-gradient-to-br from-teal-500 to-emerald-600 text-white shadow-teal-200"
          />
          <StatCard
            label="Published"
            value={published}
            loading={shiftsQuery.isPending}
            tone="bg-gradient-to-br from-sky-500 to-cyan-600 text-white shadow-sky-200"
          />
          <StatCard
            label="Saved drafts"
            value={drafts}
            loading={shiftsQuery.isPending}
            tone="bg-gradient-to-br from-amber-400 to-orange-500 text-white shadow-amber-200"
          />
        </section>

        <section className="mt-8 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {quickLinks.map((link) => (
            <Link
              key={link.to}
              to={link.to}
              className={`rounded-3xl border p-5 shadow-sm transition hover:-translate-y-0.5 hover:shadow-md ${link.card}`}
            >
              <span className={`inline-flex rounded-full px-2.5 py-1 text-[11px] font-bold ${link.chip}`}>
                Go
              </span>
              <h2 className="mt-3 text-base font-extrabold text-slate-900">{link.title}</h2>
              <p className="mt-2 text-sm font-medium text-slate-600">{link.description}</p>
              <span
                className={`mt-4 inline-flex items-center rounded-xl bg-gradient-to-r ${link.accent} px-3 py-1.5 text-xs font-bold text-white`}
              >
                Open →
              </span>
            </Link>
          ))}
        </section>

        <section className="mt-8 rounded-3xl border border-sky-200/80 bg-white/90 p-5 shadow-sm backdrop-blur">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <h2 className="text-sm font-extrabold text-slate-900">Upcoming shifts</h2>
            <Link
              to="/employer/shifts"
              className="rounded-full bg-sky-100 px-3 py-1 text-sm font-bold text-sky-800 hover:bg-sky-200"
            >
              View all
            </Link>
          </div>

          {shiftsQuery.isPending && (
            <p className="mt-4 text-sm font-medium text-slate-500">Loading shifts…</p>
          )}

          {shiftsQuery.isSuccess && upcoming.length === 0 && (
            <div className="mt-6 rounded-2xl bg-gradient-to-br from-teal-50 to-amber-50 px-4 py-8 text-center">
              <p className="text-sm font-semibold text-slate-700">No upcoming shifts</p>
              <Link
                to="/employer/post-shift"
                className="mt-3 inline-flex rounded-xl bg-gradient-to-r from-teal-500 to-emerald-500 px-4 py-2 text-sm font-bold text-white shadow-sm"
              >
                Post a shift
              </Link>
            </div>
          )}

          {upcoming.length > 0 && (
            <ul className="mt-4 divide-y divide-sky-50">
              {upcoming.map((shift) => (
                <li key={shift.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                  <div>
                    <p className="text-sm font-extrabold text-slate-900">{shift.title || 'Shift'}</p>
                    <p className="mt-0.5 text-xs font-medium text-slate-500">
                      {formatShiftDateTime(shift.startsAt)}
                    </p>
                  </div>
                  <span
                    className={`rounded-full px-2.5 py-1 text-xs font-bold ${
                      shift.status === 'Published'
                        ? 'bg-emerald-100 text-emerald-800'
                        : 'bg-amber-100 text-amber-900'
                    }`}
                  >
                    {shift.status === 'Published' ? 'Published' : 'Saved'}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </section>
      </main>
    </div>
  )
}

function StatCard({
  label,
  value,
  loading,
  tone,
}: {
  label: string
  value: number
  loading: boolean
  tone: string
}) {
  return (
    <div className={`rounded-3xl px-5 py-4 shadow-md ${tone}`}>
      <p className="text-xs font-bold uppercase tracking-wide text-white/85">{label}</p>
      <p className="mt-2 text-3xl font-extrabold">{loading ? '—' : value}</p>
    </div>
  )
}
