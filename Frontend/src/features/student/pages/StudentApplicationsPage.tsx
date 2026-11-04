import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { readApiError } from '../../../services/authService'
import {
  acceptOffer,
  getMyProfile,
  getStudentApplications,
  type StudentApplicationListItem,
} from '../../../services/studentService'

const tabs = [
  { id: 'all', label: 'All Applications' },
  { id: 'review', label: 'Under Review' },
  { id: 'offered', label: 'Offer Received' },
  { id: 'hired', label: 'Hired' },
  { id: 'archived', label: 'Archived' },
] as const

const pipeline = ['Submitted', 'Shortlisted', 'Offer Received', 'Hired'] as const
const pageSize = 5

function formatWhen(value: string) {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return value
  return date.toLocaleString(undefined, {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  })
}

function hoursLabel(startsAt: string, endsAt: string) {
  const start = new Date(startsAt)
  const end = new Date(endsAt)
  if (Number.isNaN(start.getTime()) || Number.isNaN(end.getTime())) return ''
  const hours = (end.getTime() - start.getTime()) / (1000 * 60 * 60)
  if (hours <= 0) return ''
  return `${Number.isInteger(hours) ? hours : hours.toFixed(1)} hrs/shift`
}

function statusLabel(statusName: string) {
  if (statusName === 'review' || statusName === 'shortlisted') return 'Under Review'
  if (statusName === 'offered') return 'Offer Received'
  if (statusName === 'hired') return 'Hired'
  if (statusName === 'declined') return 'Archived'
  return statusName
}

function statusTone(statusName: string) {
  if (statusName === 'offered') return 'bg-emerald-50 text-emerald-700'
  if (statusName === 'hired') return 'bg-brand-50 text-brand-700'
  if (statusName === 'declined') return 'bg-slate-100 text-slate-500'
  return 'bg-sky-50 text-sky-700'
}

function pipelineStep(statusName: string) {
  if (statusName === 'hired') return 3
  if (statusName === 'offered') return 2
  if (statusName === 'shortlisted') return 1
  if (statusName === 'review') return 0
  return 0
}

function showPipeline(statusName: string) {
  return statusName === 'review' || statusName === 'shortlisted'
}

export function StudentApplicationsPage() {
  const queryClient = useQueryClient()
  const profileQuery = useQuery({ queryKey: ['student-profile'], queryFn: getMyProfile })
  const [tab, setTab] = useState<(typeof tabs)[number]['id']>('all')
  const [keyword, setKeyword] = useState('')
  const [appliedKeyword, setAppliedKeyword] = useState('')
  const [page, setPage] = useState(1)
  const [notice, setNotice] = useState('')

  const listQuery = useQuery({
    queryKey: ['student-applications', tab, appliedKeyword, page],
    queryFn: () =>
      getStudentApplications({
        status: tab === 'all' ? undefined : tab,
        keyword: appliedKeyword || undefined,
        page,
        pageSize,
      }),
  })

  const accept = useMutation({
    mutationFn: acceptOffer,
    onSuccess: () => {
      setNotice('Offer accepted. Waiting for the shop to confirm the hire.')
      return queryClient.invalidateQueries({ queryKey: ['student-applications'] })
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  const items = listQuery.data?.items ?? []
  const total = listQuery.data?.totalCount ?? 0
  const pageCount = Math.max(1, Math.ceil(total / pageSize))

  function soon(message: string) {
    setNotice(message)
  }

  function renderCard(item: StudentApplicationListItem) {
    const step = pipelineStep(item.statusName)
    const hours = hoursLabel(item.startsAt, item.endsAt)
    return (
      <article key={item.id} className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-lg font-extrabold">{item.roleName || 'Custom role'}</h2>
              <span className={`rounded-full px-2.5 py-0.5 text-[10px] font-bold ${statusTone(item.statusName)}`}>
                {statusLabel(item.statusName)}
              </span>
            </div>
            <p className="mt-1 text-sm font-semibold text-slate-500">
              {item.businessName} · {item.hubName}
            </p>
          </div>
          <div className="text-right">
            <p className="text-xl font-extrabold text-brand-700">
              NPR {item.hourlyRateAmount}
              <span className="text-sm font-bold text-slate-400">/hr</span>
            </p>
            {hours && <p className="text-xs font-semibold text-slate-400">{hours}</p>}
          </div>
        </div>

        <div className="mt-3 flex flex-wrap gap-2">
          <span className="rounded-full bg-slate-100 px-2.5 py-1 text-[11px] font-semibold text-slate-600">
            {formatWhen(item.startsAt)} – {formatWhen(item.endsAt)}
          </span>
          {item.escrowAmount != null && (
            <span className="rounded-full bg-emerald-50 px-2.5 py-1 text-[11px] font-semibold text-emerald-700">
              Escrow Protected · NPR {item.escrowAmount}
            </span>
          )}
        </div>

        {item.statusName === 'offered' && (
          <div className="mt-4 rounded-2xl border border-emerald-100 bg-emerald-50 px-4 py-3">
            <p className="text-sm font-extrabold text-emerald-900">
              {item.acceptedAt ? 'Offer accepted' : 'Official shift offer ready'}
            </p>
            <p className="mt-1 text-xs font-semibold text-emerald-800">
              {item.floorStation}
              {item.note ? ` · ${item.note}` : ''}
            </p>
            <button
              type="button"
              disabled={!!item.acceptedAt || (accept.isPending && accept.variables === item.id)}
              onClick={() => accept.mutate(item.id)}
              className="mt-3 cursor-pointer rounded-xl bg-emerald-700 px-3 py-2 text-xs font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
            >
              {item.acceptedAt ? 'Offer Accepted' : 'Review & Accept Offer'}
            </button>
          </div>
        )}

        {showPipeline(item.statusName) && (
          <div className="mt-4">
            <p className="text-xs font-bold uppercase tracking-wide text-slate-400">Hiring pipeline progress</p>
            <div className="mt-3 grid gap-2 sm:grid-cols-4">
              {pipeline.map((label, index) => (
                <div
                  key={label}
                  className={`rounded-xl px-3 py-2 text-center text-[11px] font-bold ${
                    index <= step ? 'bg-brand-600 text-white' : 'bg-slate-100 text-slate-500'
                  }`}
                >
                  {label}
                </div>
              ))}
            </div>
            {item.note && <p className="mt-3 text-sm font-medium text-slate-600">{item.note}</p>}
            <div className="mt-3 flex flex-wrap gap-2">
              <button
                type="button"
                onClick={() => soon('Follow-up notes are not available yet.')}
                className="cursor-pointer rounded-xl border border-slate-200 px-3 py-2 text-xs font-bold text-slate-600"
              >
                Send Follow-up Note
              </button>
              <button
                type="button"
                onClick={() => soon('Shop details are not available yet.')}
                className="cursor-pointer rounded-xl border border-slate-200 px-3 py-2 text-xs font-bold text-slate-600"
              >
                View Shop Details
              </button>
              <button
                type="button"
                onClick={() => soon('Withdraw is not available yet.')}
                className="cursor-pointer text-xs font-bold text-rose-600"
              >
                Withdraw Application
              </button>
            </div>
          </div>
        )}

        {item.statusName === 'hired' && (
          <p className="mt-4 text-sm font-semibold text-brand-700">
            Hired{item.hiredAt ? ` · ${formatWhen(item.hiredAt)}` : ''}. Wage is held in escrow for this shift.
          </p>
        )}
      </article>
    )
  }

  return (
    <div className="min-h-screen bg-[#f6f7fb] font-sans text-slate-900">
      <AppHeader name={profileQuery.data?.fullName} />

      <main className="mx-auto max-w-[1440px] px-4 py-6 lg:px-6">
        <div>
          <p className="text-[11px] font-bold uppercase tracking-[0.18em] text-brand-600">Student scholar view</p>
          <h1 className="mt-2 text-3xl font-extrabold tracking-tight lg:text-4xl">My Applications</h1>
          <p className="mt-2 max-w-2xl text-sm font-medium text-slate-500">
            Track every shift request and offer from verified shops across the Kathmandu Valley.
          </p>
        </div>

        {notice && <p className="mt-4 text-sm font-bold text-brand-700">{notice}</p>}

        <section className="mt-6">
          <div className="flex flex-wrap gap-2 text-xs font-bold">
            {tabs.map((item) => (
              <button
                key={item.id}
                type="button"
                onClick={() => {
                  setTab(item.id)
                  setPage(1)
                }}
                className={`cursor-pointer rounded-full px-3 py-1.5 ${tab === item.id ? 'bg-brand-600 text-white' : 'bg-white text-slate-600'}`}
              >
                {item.label}
              </button>
            ))}
          </div>

          <form
            className="mt-3 flex flex-wrap gap-2"
            onSubmit={(event) => {
              event.preventDefault()
              setAppliedKeyword(keyword.trim())
              setPage(1)
            }}
          >
            <input
              value={keyword}
              onChange={(event) => setKeyword(event.target.value)}
              placeholder="Filter by role or company"
              className="min-w-52 flex-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm outline-none"
            />
            <button
              type="submit"
              className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white"
            >
              Search
            </button>
          </form>

          <div className="mt-4 space-y-4">
            {listQuery.isPending && (
              <p className="rounded-2xl border border-slate-200 bg-white p-6 text-sm font-semibold text-slate-500">
                Loading applications.
              </p>
            )}
            {listQuery.isError && (
              <p className="rounded-2xl border border-rose-200 bg-white p-6 text-sm font-semibold text-rose-600">
                {readApiError(listQuery.error)}
              </p>
            )}
            {listQuery.isSuccess && items.length === 0 && (
              <p className="rounded-2xl border border-slate-200 bg-white p-8 text-center text-sm font-semibold text-slate-500">
                No applications in this filter.
              </p>
            )}
            {items.map(renderCard)}
          </div>

          {total > pageSize && (
            <div className="mt-4 flex items-center justify-between text-sm font-bold text-slate-600">
              <button
                type="button"
                disabled={page <= 1}
                onClick={() => setPage((current) => current - 1)}
                className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 disabled:cursor-not-allowed disabled:opacity-50"
              >
                Previous
              </button>
              <span>
                Page {page} of {pageCount}
              </span>
              <button
                type="button"
                disabled={page >= pageCount}
                onClick={() => setPage((current) => current + 1)}
                className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 disabled:cursor-not-allowed disabled:opacity-50"
              >
                Next
              </button>
            </div>
          )}
        </section>
      </main>
    </div>
  )
}
