import { useEffect, useState, type ReactNode } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { readApiError } from '../../../services/authService'
import { getMyShifts, type EmployerShiftSummary } from '../../../services/shiftService'
import { formatShiftDateTime } from '../../../utils/shiftSchedule'

function rupees(amount: number) {
  return `₹ ${amount.toLocaleString('en-IN')}`
}

function shiftDate(value: string) {
  return formatShiftDateTime(value)
}

function StatusBadge({ status }: { status: string }) {
  const published = status === 'Published'
  return (
    <span
      className={`inline-flex rounded-full px-2.5 py-1 text-xs font-bold ${
        published ? 'bg-emerald-50 text-emerald-700' : 'bg-slate-100 text-slate-600'
      }`}
    >
      {published ? 'Published' : 'Saved'}
    </span>
  )
}

function paymentLabel(shift: EmployerShiftSummary) {
  const hourly = `${rupees(shift.hourlyRateAmount)}/hr`
  if (shift.escrowAmount == null) return hourly
  return `${hourly} · ${rupees(shift.escrowAmount)}`
}

const pageSize = 5

export function EmployerShiftListPage() {
  const location = useLocation()
  const navigate = useNavigate()
  const [showUpdated] = useState(() => Boolean((location.state as { updated?: boolean } | null)?.updated))
  const [statusFilter, setStatusFilter] = useState<'all' | 'Published' | 'Draft'>('all')
  const [page, setPage] = useState(1)
  const shiftsQuery = useQuery({ queryKey: ['employer-shifts'], queryFn: getMyShifts })
  const shifts = Array.isArray(shiftsQuery.data) ? shiftsQuery.data : []
  const publishedCount = shifts.filter((shift) => shift.status === 'Published').length
  const savedCount = shifts.length - publishedCount
  const visibleShifts = shifts.filter((shift) => statusFilter === 'all' || shift.status === statusFilter)
  const pageCount = Math.max(1, Math.ceil(visibleShifts.length / pageSize))
  const currentPage = Math.min(page, pageCount)
  const pagedShifts = visibleShifts.slice((currentPage - 1) * pageSize, currentPage * pageSize)

  function chooseFilter(next: 'all' | 'Published' | 'Draft') {
    setStatusFilter(next)
    setPage(1)
  }

  useEffect(() => {
    if (!showUpdated) return
    navigate(location.pathname, { replace: true, state: null })
  }, [showUpdated, location.pathname, navigate])

  return (
    <main className="mx-auto max-w-[1440px] px-4 py-5 lg:px-6">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-3xl font-extrabold tracking-tight">My Shifts</h1>
          <p className="mt-2 text-sm font-medium text-slate-500">Shifts saved or published from your shop.</p>
        </div>
        {shifts.length > 0 && (
          <div className="flex gap-2">
            <FilterButton active={statusFilter === 'all'} onClick={() => chooseFilter('all')}>
              All {shifts.length}
            </FilterButton>
            <FilterButton active={statusFilter === 'Published'} onClick={() => chooseFilter('Published')}>
              Published {publishedCount}
            </FilterButton>
            <FilterButton active={statusFilter === 'Draft'} onClick={() => chooseFilter('Draft')}>
              Saved {savedCount}
            </FilterButton>
          </div>
        )}
      </div>

      {showUpdated && (
        <p className="mt-4 rounded-xl bg-emerald-50 px-4 py-3 text-sm font-semibold text-emerald-700">
          Shift updated.
        </p>
      )}

      {shiftsQuery.isPending && <p className="mt-6 text-sm font-medium text-slate-500">Loading shifts...</p>}

      {shiftsQuery.isError && (
        <p className="mt-6 text-sm font-semibold text-rose-600">{readApiError(shiftsQuery.error)}</p>
      )}

      {shiftsQuery.isSuccess && shifts.length === 0 && (
        <div className="mt-6 rounded-3xl border border-slate-200 bg-white px-6 py-14 text-center">
          <h2 className="text-lg font-extrabold">No shifts yet</h2>
          <p className="mt-2 text-sm font-medium text-slate-500">
            Save a draft from Post a Shift, and it will appear here.
          </p>
          <Link
            to="/employer/post-shift"
            className="mt-5 inline-block rounded-xl bg-brand-600 px-4 py-2.5 text-sm font-bold text-white"
          >
            Post a Shift
          </Link>
        </div>
      )}

      {shifts.length > 0 && visibleShifts.length === 0 && (
        <p className="mt-6 rounded-2xl border border-slate-200 bg-white px-4 py-8 text-center text-sm font-medium text-slate-500">
          No {statusFilter === 'Published' ? 'published' : 'saved'} shifts.
        </p>
      )}

      {visibleShifts.length > 0 && (
        <>
          <div className="mt-6 hidden overflow-hidden rounded-3xl border border-brand-100 bg-white shadow-sm md:block">
            <table className="w-full text-left text-sm">
              <thead className="bg-brand-50 text-xs font-bold uppercase tracking-wide text-brand-700">
                <tr>
                  <th className="px-4 py-3 font-bold">Shift Title</th>
                  <th className="px-4 py-3 font-bold">Job Category</th>
                  <th className="px-4 py-3 font-bold">Location</th>
                  <th className="px-4 py-3 font-bold">Salary / Payment</th>
                  <th className="px-4 py-3 font-bold">Shift Date</th>
                  <th className="px-4 py-3 font-bold">Status</th>
                  <th className="px-4 py-3 font-bold">Action</th>
                </tr>
              </thead>
              <tbody>
                {pagedShifts.map((shift) => (
                  <tr key={shift.id} className="border-b border-slate-100 last:border-0 hover:bg-brand-50/50">
                    <td className="px-4 py-3.5 font-bold text-brand-700">{shift.title}</td>
                    <td className="px-4 py-3.5">
                      <span className="rounded-full bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-600">
                        {shift.categoryName}
                      </span>
                    </td>
                    <td className="px-4 py-3.5 font-medium text-slate-600">{shift.location}</td>
                    <td className="px-4 py-3.5 font-bold text-brand-700">{paymentLabel(shift)}</td>
                    <td className="px-4 py-3.5 font-medium text-slate-600">{shiftDate(shift.startsAt)}</td>
                    <td className="px-4 py-3.5">
                      <StatusBadge status={shift.status} />
                    </td>
                    <td className="px-4 py-3.5">
                      <div className="flex flex-wrap items-center gap-2">
                        <Link
                          to={`/employer/shifts/${shift.id}/edit`}
                          className="inline-block rounded-full border border-sky-200 bg-sky-50 px-3 py-1.5 text-xs font-bold text-sky-700 hover:border-sky-400"
                        >
                          View
                        </Link>
                        {shift.status === 'Published' ? (
                          <span className="inline-block cursor-not-allowed rounded-full bg-slate-200 px-3 py-1.5 text-xs font-bold text-slate-400">
                            Edit
                          </span>
                        ) : (
                          <Link
                            to={`/employer/shifts/${shift.id}/edit`}
                            className="inline-block rounded-full bg-brand-600 px-3 py-1.5 text-xs font-bold text-white hover:bg-brand-700"
                          >
                            Edit
                          </Link>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="mt-6 space-y-3 md:hidden">
            {pagedShifts.map((shift) => (
              <article key={shift.id} className="rounded-2xl border border-brand-100 bg-white p-4 shadow-sm">
                <div className="flex items-start justify-between gap-3">
                  <h2 className="text-base font-extrabold text-brand-700">{shift.title}</h2>
                  <StatusBadge status={shift.status} />
                </div>
                <p className="mt-2 text-xs font-bold text-slate-500">{shift.categoryName}</p>
                <dl className="mt-3 space-y-1.5 text-sm">
                  <div className="flex justify-between gap-3">
                    <dt className="font-medium text-slate-400">Location</dt>
                    <dd className="text-right font-semibold text-slate-700">{shift.location}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="font-medium text-slate-400">Payment</dt>
                    <dd className="text-right font-bold text-brand-700">{paymentLabel(shift)}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="font-medium text-slate-400">Date</dt>
                    <dd className="text-right font-semibold text-slate-700">{shiftDate(shift.startsAt)}</dd>
                  </div>
                </dl>
                <div className="mt-4 flex flex-wrap gap-2">
                  <Link
                    to={`/employer/shifts/${shift.id}/edit`}
                    className="inline-block rounded-full border border-sky-200 bg-sky-50 px-4 py-2 text-sm font-bold text-sky-700"
                  >
                    View
                  </Link>
                  {shift.status === 'Published' ? (
                    <span className="inline-block cursor-not-allowed rounded-full bg-slate-200 px-4 py-2 text-sm font-bold text-slate-400">
                      Edit
                    </span>
                  ) : (
                    <Link
                      to={`/employer/shifts/${shift.id}/edit`}
                      className="inline-block rounded-full bg-brand-600 px-4 py-2 text-sm font-bold text-white"
                    >
                      Edit
                    </Link>
                  )}
                </div>
              </article>
            ))}
          </div>

          {visibleShifts.length > pageSize && (
            <div className="mt-4 flex items-center justify-between text-sm font-bold text-slate-600">
              <button
                type="button"
                disabled={currentPage <= 1}
                onClick={() => setPage((current) => Math.max(1, current - 1))}
                className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 disabled:cursor-not-allowed disabled:opacity-50"
              >
                Previous
              </button>
              <span>
                Page {currentPage} of {pageCount}
              </span>
              <button
                type="button"
                disabled={currentPage >= pageCount}
                onClick={() => setPage((current) => Math.min(pageCount, current + 1))}
                className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 disabled:cursor-not-allowed disabled:opacity-50"
              >
                Next
              </button>
            </div>
          )}
        </>
      )}
    </main>
  )
}

function FilterButton({
  active,
  onClick,
  children,
}: {
  active: boolean
  onClick: () => void
  children: ReactNode
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      className={`cursor-pointer rounded-full px-3 py-1.5 text-xs font-bold ${
        active ? 'bg-brand-600 text-white' : 'bg-white text-slate-600 ring-1 ring-slate-200 hover:bg-brand-50'
      }`}
    >
      {children}
    </button>
  )
}
