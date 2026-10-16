import type { FormEvent, ReactNode } from 'react'

type AuthFormCardProps = {
  title: string
  subtitle: string
  submitLabel: string
  pending?:boolean
  children: ReactNode
  onSubmit: (event: FormEvent) => void
}

export function AuthFormCard({ title, subtitle, submitLabel,pending, children, onSubmit }: AuthFormCardProps) {
  return (
    <section className="w-full max-w-md space-y-6 rounded-3xl border border-slate-200/90 bg-white p-6 shadow-xl shadow-slate-200/50 sm:p-8 lg:max-w-none">
      <div className="space-y-1.5">
        <h2 className="text-2xl font-bold tracking-tight text-slate-900">{title}</h2>
        <p className="text-sm text-slate-500">{subtitle}</p>
      </div>
      <form className="space-y-4" onSubmit={onSubmit}>
        {children}
        <button 
        type="submit" 
        disabled={pending}
        className="w-full rounded-xl bg-brand-600 py-3 text-sm font-semibold text-white">
          {submitLabel}
        </button>
      </form>
    </section>
  )
}