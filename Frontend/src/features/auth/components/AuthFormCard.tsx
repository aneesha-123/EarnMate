import type { FormEvent, ReactNode } from 'react'

type AuthFormCardProps = {
  title: string
  subtitle: string
  submitLabel: string
  pending?:boolean
  children: ReactNode
  onSubmit: (event: FormEvent) => void
  className?: string
}

export function AuthFormCard({ title, subtitle, submitLabel, pending, children, onSubmit, className = 'max-w-[340px]' }: AuthFormCardProps) {
  return (
    <section className={`w-full space-y-5 rounded-[28px] border border-white bg-white p-5 shadow-xl shadow-brand-700/10 sm:p-6 ${className}`}>
      <div className="space-y-1">
        <h2 className="text-xl font-extrabold tracking-tight text-slate-900">{title}</h2>
        <p className="text-sm text-slate-500">{subtitle}</p>
      </div>
      <form className="space-y-4" onSubmit={onSubmit}>
        {children}
        <button
          type="submit"
          disabled={pending}
          className="w-full cursor-pointer rounded-full bg-brand-600 py-3 text-sm font-semibold text-white disabled:opacity-60"
        >
          {submitLabel}
        </button>
      </form>
    </section>
  )
}