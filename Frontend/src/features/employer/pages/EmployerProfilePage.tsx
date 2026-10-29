import { useQuery } from '@tanstack/react-query'
import { readApiError } from '../../../services/authService'
import { getMyEmployerProfile } from '../../../services/employerService'

export function EmployerProfilePage() {
  const profileQuery = useQuery({
    queryKey: ['employer-profile'],
    queryFn: getMyEmployerProfile,
  })

  const profile = profileQuery.data
  const initials = profile?.businessName
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('')

  return (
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
                <h1 className="font-sans text-2xl font-bold tracking-tight">{profile.businessName}</h1>
                <p className="mt-1 font-sans text-sm font-normal text-slate-500">
                  {profile.categoryName} • {profile.hubName}
                </p>
              </div>
            </section>

            <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
              <h2 className="font-sans text-base font-bold">Business</h2>
              <div className="mt-5 grid gap-4 sm:grid-cols-2">
                <Field label="Business / store name" value={profile.businessName} />
                <Field label="Owner / manager" value={profile.ownerName} />
                <Field label="Category" value={profile.categoryName} />
                <Field label="Valley hub" value={profile.hubName} />
                <Field label="PAN / VAT" value={profile.panNumber} />
              </div>
            </section>

            <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
              <h2 className="font-sans text-base font-bold">Contact</h2>
              <div className="mt-5 grid gap-4 sm:grid-cols-2">
                <Field label="Email" value={profile.email || '—'} />
                <Field label="Phone / mobile" value={profile.phone || '—'} />
              </div>
            </section>
          </div>
        )}
      </main>
  )
}

function Field({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <p className="font-sans text-xs font-medium text-slate-500">{label}</p>
      <p className="mt-1.5 rounded-xl bg-slate-50 px-3 py-3 font-sans text-sm font-semibold text-slate-900">{value}</p>
    </div>
  )
}