import { useQuery } from '@tanstack/react-query'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { getMyProfile } from '../../../services/studentService'
import { readApiError } from '../../../services/authService'

export function StudentProfilePage() {
  const profileQuery = useQuery({
    queryKey: ['student-profile'],
    queryFn: getMyProfile,
  })

  const profile = profileQuery.data
  const initials = profile?.fullName
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('')

  return (
    <div className="min-h-screen bg-[#f6f7fb] font-sans text-slate-900">
      <AppHeader name={profile?.fullName} />

      <main className="mx-auto max-w-5xl px-6 py-8">
        {profileQuery.isPending && <p className="text-sm text-slate-500">Loading profile...</p>}
        {profileQuery.isError && (
          <p className="text-sm font-medium text-rose-600">{readApiError(profileQuery.error)}</p>
        )}
        {profile && (
          <div className="space-y-6">
            <section className="flex items-center gap-4 rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
              <span className="flex h-16 w-16 items-center justify-center rounded-full bg-brand-100 text-lg font-extrabold text-brand-700">
                {initials}
              </span>
              <div>
                <h1 className="font-sans text-2xl font-bold tracking-tight">{profile.fullName}</h1>
                <p className="mt-1 font-sans text-sm font-normal text-slate-500">
                  {profile.courseName} • {profile.semesterName} • {profile.collegeName}
                </p>
              </div>
            </section>

            <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
              <div className="flex items-start gap-3">
                <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-brand-100 text-brand-700">
                  <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="1.8">
                    <circle cx="12" cy="8" r="3.2" />
                    <path d="M5 19.2c1.4-2.8 3.8-4.2 7-4.2s5.6 1.4 7 4.2" />
                  </svg>
                </span>
                <div>
                  <h2 className="font-sans text-base font-bold">Personal & Contact Credentials</h2>
                  <p className="mt-0.5 font-sans text-sm font-normal text-slate-500">
                    Information verified for local merchant communications
                  </p>
                </div>
              </div>
              <div className="mt-5 grid gap-4 sm:grid-cols-2">
                <ContactField label="Legal full name" value={profile.fullName} />
                <ContactField label="College email" value={profile.email || '—'} />
                <ContactField label="Phone / mobile" value={profile.phone || '—'} />
              </div>
            </section>

            <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
              <div className="flex items-start gap-3">
                <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-brand-100 text-brand-700">
                  <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="1.8">
                    <path d="M4 10.5 12 4l8 6.5" />
                    <path d="M6 9.5V20h12V9.5" />
                    <path d="M10 20v-6h4v6" />
                  </svg>
                </span>
                <div>
                  <h2 className="font-sans text-base font-bold">Academic Institution & Zero-Clash Matrix</h2>
                  <p className="mt-0.5 font-sans text-sm font-normal text-slate-500">
                    Live timetable mapping locks work dispatches during scheduled lectures
                  </p>
                </div>
              </div>
              <div className="mt-5 grid gap-4 sm:grid-cols-3">
                <Stat label="Board / campus" value={profile.collegeName} />
                <Stat label="Enrolled program" value={profile.courseName} />
                <Stat label="Current standing" value={profile.semesterName} />
              </div>
            </section>
          </div>
        )}
      </main>
    </div>
  )
}

function ContactField({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <p className="font-sans text-xs font-medium text-slate-500">{label}</p>
      <p className="mt-1.5 rounded-xl bg-slate-50 px-3 py-3 font-sans text-sm font-semibold text-slate-900">{value}</p>
    </div>
  )
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-2xl bg-slate-50 px-4 py-4">
      <p className="font-sans text-[11px] font-medium uppercase tracking-wide text-slate-400">{label}</p>
      <p className="mt-2 font-sans text-base font-bold text-slate-900">{value}</p>
    </div>
  )
}
