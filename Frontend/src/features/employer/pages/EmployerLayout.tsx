import { useQuery } from '@tanstack/react-query'
import { Outlet } from 'react-router-dom'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { getMyEmployerProfile } from '../../../services/employerService'

export function EmployerLayout() {
  const profileQuery = useQuery({
    queryKey: ['employer-profile'],
    queryFn: getMyEmployerProfile,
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
      <Outlet />
    </div>
  )
}
