type EmployerSectionPageProps = {
  title: string
}

export function EmployerSectionPage({ title }: EmployerSectionPageProps) {
  return (
    <main className="mx-auto max-w-5xl px-6 py-16">
      <h1 className="font-sans text-3xl font-bold tracking-tight text-slate-900">{title}</h1>
    </main>
  )
}
