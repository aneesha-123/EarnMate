type Role = 'student' | 'employer'

type RoleToggleProps = {
  role: Role
  onChange: (role: Role) => void
}

export function RoleToggle({ role, onChange }: RoleToggleProps) {
  const item = (value: Role, label: string) => (
    <button
      type="button"
      onClick={() => onChange(value)}
      className={
        role === value
          ? 'rounded-lg bg-white py-2.5 text-brand-600 shadow-sm'
          : 'rounded-lg py-2.5 text-slate-600'
      }
    >
      {label}
    </button>
  )

  return (
    <div className="grid grid-cols-2 gap-1 rounded-xl bg-slate-100 p-1 text-center text-xs font-semibold">
      {item('student', 'Student Scholar')}
      {item('employer', 'Shop / Employer')}
    </div>
  )
}