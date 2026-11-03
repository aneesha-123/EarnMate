import { useEffect, useState } from 'react'

const roleClaim = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role'

export function readSessionRole(): string | null {
  const token = localStorage.getItem('earnmate_token')
  if (!token) return null
  const segment = token.split('.')[1]
  if (!segment) return null

  try {
    const padded = segment.replace(/-/g, '+').replace(/_/g, '/')
    const json = JSON.parse(atob(padded)) as Record<string, unknown>
    const role = json.role ?? json[roleClaim]
    return typeof role === 'string' ? role : null
  } catch {
    return null
  }
}

export function useSessionRole() {
  const [role, setRole] = useState(readSessionRole)

  useEffect(() => {
    function sync() {
      setRole(readSessionRole())
    }

    window.addEventListener('storage', sync)
    window.addEventListener('focus', sync)
    return () => {
      window.removeEventListener('storage', sync)
      window.removeEventListener('focus', sync)
    }
  }, [])

  return role
}
