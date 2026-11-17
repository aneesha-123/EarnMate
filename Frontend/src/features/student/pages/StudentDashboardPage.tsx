import { Link } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { readApiError } from '../../../services/authService'
import { getMyProfile, getStudentApplications } from '../../../services/studentService'
import { formatShiftWhen } from '../../../utils/shiftSchedule'

const quickLinks = [
  {
    to: '/student/jobs',
    title: 'Search jobs',
    description: 'Find clash-free shifts near campus.',
    accent: 'from-teal-500 to-emerald-500',
    chip: 'bg-teal-100 text-teal-800',
    card: 'border-teal-200/80 bg-gradient-to-br from-white via-teal-50 to-emerald-50',
  },
  {
    to: '/student/applications',
    title: 'My applications',
    description: 'Track offers, hires, and attendance QR.',
    accent: 'from-sky-500 to-cyan-500',
    chip: 'bg-sky-100 text-sky-800',
    card: 'border-sky-200/80 bg-gradient-to-br from-white via-sky-50 to-cyan-50',
  },
  {
    to: '/student/payouts',
    title: 'Payouts',
    description: 'Check payout account and transfer history.',
    accent: 'from-amber-500 to-orange-400',
    chip: 'bg-amber-100 text-amber-900',
    card: 'border-amber-200/80 bg-gradient-to-br from-white via-amber-50 to-orange-50',
  },
] as const

function statusTone(statusName: string) {
  if (statusName === 'hired') return 'bg-emerald-100 text-emerald-800'
  if (statusName === 'offered') return 'bg-amber-100 text-amber-900'
  if (statusName === 'shortlisted') return 'bg-sky-100 text-sky-800'
  if (statusName === 'declined') return 'bg-rose-100 text-rose-700'
  return 'bg-teal-100 text-teal-800'
}

export function StudentDashboardPage() {
  const profileQuery = useQuery({
    queryKey: ['student-profile'],
    queryFn: getMyProfile,
  })
  const applicationsQuery = useQuery({
    queryKey: ['student-applications', 'dashboard'],
    queryFn: () => getStudentApplications({ page: 1, pageSize: 8 }),
  })

  const profile = profileQuery.data
  const items = applicationsQuery.data?.items ?? []
  const total = applicationsQuery.data?.totalCount ?? 0
  const offered = items.filter((item) => item.statusName === 'offered' && !item.acceptedAt).length
  const hired = items.filter((item) => item.statusName === 'hired').length
  const underReview = items.filter(
    (item) => item.statusName === 'review' || item.statusName === 'shortlisted',
  ).length

  return (
    <div className="min-h-screen bg-[linear-gradient(165deg,#e8f8f4_0%,#f0f9ff_42%,#fff7ed_100%)]">
      <AppHeader name={profile?.fullName} />
      <main className="mx-auto max-w-5xl px-4 py-8 lg:px-6">
        <section className="overflow-hidden rounded-[2rem] border border-teal-200/70 bg-gradient-to-br from-teal-600 via-brand-600 to-cyan-600 px-6 py-7 text-white shadow-lg shadow-teal-200/60 sm:px-8">
          <p className="text-xs font-bold uppercase tracking-[0.16em] text-teal-100">Student dashboard</p>
          <h1 className="mt-2 text-3xl font-extrabold tracking-tight sm:text-4xl">
            {profile?.fullName ? `Welcome, ${profile.fullName.split(' ')[0]}` : 'Dashboard'}
          </h1>
          <p className="mt-2 max-w-xl text-sm font-medium text-teal-50/95">
            Your hub for jobs, applications, and payouts
            {profile?.collegeName ? ` at ${profile.collegeName}` : ''}.
          </p>
        </section>

        {(profileQuery.isError || applicationsQuery.isError) && (
          <p className="mt-4 text-sm font-semibold text-rose-600">
            {readApiError(profileQuery.error ?? applicationsQuery.error)}
          </p>
        )}

        <section className="mt-6 grid gap-3 sm:grid-cols-3">
          <StatCard
            label="Applications"
            value={total}
            loading={applicationsQuery.isPending}
            tone="bg-gradient-to-br from-teal-500 to-emerald-600 text-white shadow-teal-200"
          />
          <StatCard
            label="Under review"
            value={underReview}
            loading={applicationsQuery.isPending}
            tone="bg-gradient-to-br from-sky-500 to-cyan-600 text-white shadow-sky-200"
          />
          <StatCard
            label="Offers / hired"
            value={offered + hired}
            loading={applicationsQuery.isPending}
            tone="bg-gradient-to-br from-amber-400 to-orange-500 text-white shadow-amber-200"
          />
        </section>

        <section className="mt-8 grid gap-4 sm:grid-cols-3">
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

        <section className="mt-8 rounded-3xl border border-cyan-200/80 bg-white/90 p-5 shadow-sm backdrop-blur">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <h2 className="text-sm font-extrabold text-slate-900">Recent applications</h2>
            <Link
              to="/student/applications"
              className="rounded-full bg-teal-100 px-3 py-1 text-sm font-bold text-teal-800 hover:bg-teal-200"
            >
              View all
            </Link>
          </div>

          {applicationsQuery.isPending && (
            <p className="mt-4 text-sm font-medium text-slate-500">Loading applications…</p>
          )}

          {applicationsQuery.isSuccess && items.length === 0 && (
            <div className="mt-6 rounded-2xl bg-gradient-to-br from-teal-50 to-sky-50 px-4 py-8 text-center">
              <p className="text-sm font-semibold text-slate-700">No applications yet</p>
              <Link
                to="/student/jobs"
                className="mt-3 inline-flex rounded-xl bg-gradient-to-r from-teal-500 to-emerald-500 px-4 py-2 text-sm font-bold text-white shadow-sm"
              >
                Search jobs
              </Link>
            </div>
          )}

          {items.length > 0 && (
            <ul className="mt-4 divide-y divide-teal-50">
              {items.slice(0, 5).map((item) => (
                <li key={item.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
                  <div>
                    <p className="text-sm font-extrabold text-slate-900">
                      {item.roleName || 'Custom role'} · {item.businessName}
                    </p>
                    <p className="mt-0.5 text-xs font-medium text-slate-500">
                      {formatShiftWhen(item.startsAt)}
                    </p>
                  </div>
                  <span
                    className={`rounded-full px-2.5 py-1 text-xs font-bold capitalize ${statusTone(item.statusName)}`}
                  >
                    {item.statusName}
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
