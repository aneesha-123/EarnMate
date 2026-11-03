import { useQuery } from '@tanstack/react-query'
import { Link, Outlet } from 'react-router-dom'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { useSessionRole } from '../../../api/session'
import { getMyEmployerProfile } from '../../../services/employerService'

export function EmployerLayout() {
  const role = useSessionRole()
  const isEmployer = role === 'Employer'
  const profileQuery = useQuery({
    queryKey: ['employer-profile'],
    queryFn: getMyEmployerProfile,
    enabled: isEmployer,
  })
  const profile = profileQuery.data

  return (
    <div className="min-h-screen bg-[#f6f7fb] font-sans text-slate-900">
      <AppHeader
        variant="employer"
        businessName={profile?.businessName}
        hubName={profile?.hubName}
        ownerName={profile?.ownerName}
      />
      {isEmployer ? (
        <Outlet />
      ) : (
        <main className="mx-auto max-w-xl px-6 py-16 text-center">
          <h1 className="text-2xl font-extrabold">Employer sign-in required</h1>
          <p className="mt-3 text-sm font-medium text-slate-500">
            The candidate list stays empty because this browser is signed in as a student. Sign in with the shop account to load candidates.
          </p>
          <Link to="/login" className="mt-6 inline-block rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white">
            Go to login
          </Link>
        </main>
      )}
    </div>
  )
}
