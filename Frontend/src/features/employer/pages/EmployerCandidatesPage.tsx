import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getColleges, readApiError } from '../../../services/authService'
import {
  declineCandidate,
  getCandidate,
  getCandidates,
  hireCandidate,
  inviteCandidate,
  offerCandidate,
  shortlistCandidate,
  type CandidateListItem,
} from '../../../services/candidateService'

const tabs = [
  { id: 'all', label: 'All Candidates' },
  { id: 'review', label: 'Needs Review' },
  { id: 'shortlisted', label: 'Shortlisted' },
  { id: 'offered', label: 'Offered' },
  { id: 'interview', label: 'Interviews' },
  { id: 'hired', label: 'Hired' },
] as const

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

function initials(name: string) {
  const letters = name
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('')
  return letters || 'EM'
}

function skillsOf(value: string) {
  return value
    .split(',')
    .map((skill) => skill.trim())
    .filter(Boolean)
}

function collegeLine(person: { collegeName: string; courseName: string; semesterName: string }) {
  return `${person.collegeName} (${person.courseName}, ${person.semesterName})`
}

export function EmployerCandidatesPage() {
  const queryClient = useQueryClient()
  const [tab, setTab] = useState<(typeof tabs)[number]['id']>('all')
  const [keyword, setKeyword] = useState('')
  const [collegeId, setCollegeId] = useState<number | null>(null)
  const [page, setPage] = useState(1)
  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [notice, setNotice] = useState('')
  const [inviteOpen, setInviteOpen] = useState(false)
  const [studentUserId, setStudentUserId] = useState('')
  const [inviteShiftId, setInviteShiftId] = useState('')

  const collegesQuery = useQuery({ queryKey: ['colleges'], queryFn: getColleges })
  const listQuery = useQuery({
    queryKey: ['employer-candidates', tab, keyword, collegeId, page],
    queryFn: () =>
      getCandidates({
        status: tab === 'all' ? undefined : tab,
        keyword: keyword.trim() || undefined,
        collegeId: collegeId ?? undefined,
        page,
        pageSize,
      }),
  })

  const items = listQuery.data?.items ?? []
  const total = listQuery.data?.totalCount ?? 0
  const pageCount = Math.max(1, Math.ceil(total / pageSize))

  useEffect(() => {
    const rows = listQuery.data?.items
    if (!rows) return
    if (!rows.length) {
      setSelectedId(null)
      return
    }
    setSelectedId((current) => (current != null && rows.some((row) => row.id === current) ? current : rows[0].id))
  }, [listQuery.data])

  const detailQuery = useQuery({
    queryKey: ['employer-candidate', selectedId],
    queryFn: () => getCandidate(selectedId as number),
    enabled: selectedId != null,
  })

  function refresh() {
    return Promise.all([
      queryClient.invalidateQueries({ queryKey: ['employer-candidates'] }),
      queryClient.invalidateQueries({ queryKey: ['employer-candidate'] }),
    ])
  }

  function onSaved(message: string) {
    setNotice(message)
    return refresh()
  }

  const shortlist = useMutation({
    mutationFn: shortlistCandidate,
    onSuccess: () => onSaved('Candidate shortlisted.'),
    onError: (error) => setNotice(readApiError(error)),
  })
  const offer = useMutation({
    mutationFn: ({ id, shiftId }: { id: number; shiftId: number }) => offerCandidate(id, shiftId),
    onSuccess: () => onSaved('Shift offer sent.'),
    onError: (error) => setNotice(readApiError(error)),
  })
  const hire = useMutation({
    mutationFn: hireCandidate,
    onSuccess: (result) => onSaved(`Wage placed in escrow${result.escrowAmount != null ? ` · NPR ${result.escrowAmount}` : ''}.`),
    onError: (error) => setNotice(readApiError(error)),
  })
  const decline = useMutation({
    mutationFn: declineCandidate,
    onSuccess: () => onSaved('Candidate declined.'),
    onError: (error) => setNotice(readApiError(error)),
  })
  const invite = useMutation({
    mutationFn: () => inviteCandidate(Number(studentUserId), Number(inviteShiftId)),
    onSuccess: (result) => {
      setInviteOpen(false)
      setStudentUserId('')
      if (result.id) setSelectedId(result.id)
      return onSaved('Shift invite sent.')
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  const busy = shortlist.isPending || offer.isPending || hire.isPending || decline.isPending || invite.isPending
  const detail = detailQuery.data

  function sendOffer(person: CandidateListItem) {
    offer.mutate({ id: person.id, shiftId: person.shiftId })
  }

  return (
    <div className="font-sans text-slate-900">
      <main className="mx-auto max-w-[1440px] px-4 py-6 lg:px-6">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <h1 className="text-3xl font-extrabold tracking-tight">Review Student Candidates</h1>
            <p className="mt-2 max-w-3xl text-sm font-medium text-slate-500">
              Review students who applied to your published shifts, send a shift offer, and place the wage in escrow when you confirm the hire.
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            <button type="button" onClick={() => setNotice('Export is not available yet.')} className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs font-bold text-slate-600">
              Export Shortlist
            </button>
            <button
              type="button"
              onClick={() => {
                setInviteOpen((open) => !open)
                if (detail) setInviteShiftId(String(detail.shiftId))
              }}
              className="cursor-pointer rounded-xl bg-brand-600 px-3 py-2 text-xs font-bold text-white"
            >
              Invite by Student ID
            </button>
          </div>
        </div>

        {inviteOpen && (
          <form
            className="mt-4 flex flex-wrap items-end gap-2 rounded-2xl border border-slate-200 bg-white p-4"
            onSubmit={(event) => {
              event.preventDefault()
              invite.mutate()
            }}
          >
            <label className="text-xs font-bold text-slate-500">
              Student user id
              <input
                value={studentUserId}
                onChange={(event) => setStudentUserId(event.target.value)}
                inputMode="numeric"
                required
                className="mt-1 block w-40 rounded-xl border border-slate-200 px-3 py-2 text-sm font-semibold text-slate-900 outline-none"
              />
            </label>
            <label className="text-xs font-bold text-slate-500">
              Published shift id
              <input
                value={inviteShiftId}
                onChange={(event) => setInviteShiftId(event.target.value)}
                inputMode="numeric"
                required
                className="mt-1 block w-40 rounded-xl border border-slate-200 px-3 py-2 text-sm font-semibold text-slate-900 outline-none"
              />
            </label>
            <button type="submit" disabled={busy} className="cursor-pointer rounded-xl bg-brand-700 px-3 py-2 text-sm font-bold text-white disabled:cursor-not-allowed disabled:opacity-60">
              Send invite
            </button>
          </form>
        )}

        <div className="mt-5 grid items-start gap-5 xl:grid-cols-[minmax(0,1fr)_340px]">
          <section>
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

            <div className="mt-3 flex flex-wrap gap-2">
              <input
                value={keyword}
                onChange={(event) => {
                  setKeyword(event.target.value)
                  setPage(1)
                }}
                placeholder="Name, college, or role"
                className="min-w-52 flex-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm outline-none"
              />
              <select
                value={collegeId ?? ''}
                onChange={(event) => {
                  setCollegeId(event.target.value ? Number(event.target.value) : null)
                  setPage(1)
                }}
                className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm"
              >
                <option value="">All Campuses</option>
                {(collegesQuery.data ?? []).map((college) => (
                  <option key={college.id} value={college.id}>
                    {college.name}
                  </option>
                ))}
              </select>
            </div>

            <div className="mt-4 space-y-3">
              {listQuery.isLoading && <p className="rounded-2xl border border-slate-200 bg-white p-6 text-sm font-semibold text-slate-500">Loading candidates.</p>}
              {listQuery.isError && <p className="rounded-2xl border border-rose-200 bg-white p-6 text-sm font-semibold text-rose-600">{readApiError(listQuery.error)}</p>}
              {!listQuery.isLoading && !listQuery.isError && items.length === 0 && (
                <p className="rounded-2xl border border-slate-200 bg-white p-6 text-sm font-semibold text-slate-500">No candidates in this filter.</p>
              )}
              {items.map((person) => {
                const skills = skillsOf(person.skillNames)
                const offerLabel = person.statusName === 'offered' ? 'Offer sent' : person.statusName === 'shortlisted' ? 'Send Shift Offer' : 'Instant Shift Invite'
                return (
                  <article key={person.id} className={`rounded-2xl border bg-white p-4 shadow-sm ${selectedId === person.id ? 'border-brand-300' : 'border-slate-200'}`}>
                    <button type="button" onClick={() => setSelectedId(person.id)} className="w-full cursor-pointer text-left">
                      <div className="flex flex-wrap items-start justify-between gap-3">
                        <div className="flex gap-3">
                          <span className="flex h-11 w-11 items-center justify-center rounded-full bg-brand-100 text-sm font-extrabold text-brand-700">
                            {initials(person.fullName)}
                          </span>
                          <div>
                            <div className="flex flex-wrap items-center gap-2">
                              <h2 className="text-base font-extrabold">{person.fullName}</h2>
                              <span className="rounded-full bg-brand-50 px-2 py-0.5 text-[10px] font-bold text-brand-700">{person.statusName}</span>
                            </div>
                            <p className="text-xs font-semibold text-slate-500">{collegeLine(person)}</p>
                          </div>
                        </div>
                        <p className="text-xs font-semibold text-slate-400">{formatWhen(person.appliedAt)}</p>
                      </div>
                      <p className="mt-3 text-sm font-extrabold">{person.roleName || 'Custom role'}</p>
                      <p className="text-xs font-semibold text-slate-500">
                        {formatWhen(person.startsAt)} – {formatWhen(person.endsAt)} · NPR {person.hourlyRateAmount}/hr
                      </p>
                      {person.note && <p className="mt-2 text-sm font-medium text-slate-600">{person.note}</p>}
                      {skills.length > 0 && (
                        <div className="mt-3 flex flex-wrap gap-2">
                          {skills.map((skill) => (
                            <span key={skill} className="rounded-full bg-slate-100 px-2.5 py-1 text-[11px] font-semibold text-slate-600">
                              {skill}
                            </span>
                          ))}
                        </div>
                      )}
                    </button>
                    <div className="mt-4 flex flex-wrap gap-2">
                      <button
                        type="button"
                        disabled={busy || person.statusName === 'offered' || person.statusName === 'hired'}
                        onClick={() => sendOffer(person)}
                        className="cursor-pointer rounded-xl bg-brand-600 px-3 py-2 text-xs font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
                      >
                        {offerLabel}
                      </button>
                      <button
                        type="button"
                        disabled={busy || person.statusName === 'hired'}
                        onClick={() => shortlist.mutate(person.id)}
                        className="cursor-pointer rounded-xl border border-slate-200 px-3 py-2 text-xs font-bold text-slate-600 disabled:cursor-not-allowed disabled:opacity-60"
                      >
                        Shortlist
                      </button>
                      <button
                        type="button"
                        disabled={busy || person.statusName === 'hired'}
                        onClick={() => decline.mutate(person.id)}
                        className="cursor-pointer rounded-xl border border-slate-200 px-3 py-2 text-xs font-bold text-slate-600 disabled:cursor-not-allowed disabled:opacity-60"
                      >
                        Decline
                      </button>
                    </div>
                  </article>
                )
              })}
            </div>

            {total > pageSize && (
              <div className="mt-4 flex items-center justify-between text-sm font-bold text-slate-600">
                <button type="button" disabled={page <= 1} onClick={() => setPage((current) => current - 1)} className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 disabled:cursor-not-allowed disabled:opacity-50">
                  Previous
                </button>
                <span>
                  Page {page} of {pageCount}
                </span>
                <button type="button" disabled={page >= pageCount} onClick={() => setPage((current) => current + 1)} className="cursor-pointer rounded-xl border border-slate-200 bg-white px-3 py-2 disabled:cursor-not-allowed disabled:opacity-50">
                  Next
                </button>
              </div>
            )}
          </section>

          {detail && (
            <aside className="space-y-4 rounded-3xl border border-slate-200 bg-white p-4 shadow-sm">
              <div className="flex items-start justify-between gap-3">
                <div className="flex gap-3">
                  <span className="flex h-12 w-12 items-center justify-center rounded-2xl bg-brand-600 text-sm font-extrabold text-white">{initials(detail.fullName)}</span>
                  <div>
                    <h2 className="text-lg font-extrabold">{detail.fullName}</h2>
                    <p className="text-xs font-semibold text-slate-500">Student user {detail.studentUserId}</p>
                  </div>
                </div>
                <span className="rounded-full bg-emerald-50 px-2 py-1 text-[10px] font-bold text-emerald-700">{detail.statusName}</span>
              </div>

              <section>
                <h3 className="text-sm font-extrabold">Shift</h3>
                <p className="mt-1 text-xs font-semibold text-slate-500">
                  {detail.businessName} · {detail.hubName}
                </p>
                <div className="mt-2 rounded-xl bg-slate-50 px-3 py-2 text-xs">
                  <p className="font-extrabold">{detail.roleName || 'Custom role'}</p>
                  <p className="font-medium text-slate-500">{detail.floorStation}</p>
                  <p className="font-bold text-emerald-700">
                    {formatWhen(detail.startsAt)} – {formatWhen(detail.endsAt)}
                  </p>
                </div>
              </section>

              <section>
                <h3 className="text-sm font-extrabold">Shift skills</h3>
                <ul className="mt-2 space-y-1 text-xs font-semibold text-slate-600">
                  {skillsOf(detail.skillNames).map((item) => (
                    <li key={item}>{item}</li>
                  ))}
                  {skillsOf(detail.skillNames).length === 0 && <li>No skills saved on this shift.</li>}
                </ul>
              </section>

              <section className="rounded-2xl border border-brand-100 bg-brand-50 p-3">
                <h3 className="text-sm font-extrabold">Confirm & Place in Escrow</h3>
                <p className="mt-1 text-xs font-semibold text-slate-600">
                  {detail.roleName || 'Shift'} · NPR {detail.hourlyRateAmount}/hr
                  {detail.escrowAmount != null ? ` · shift budget NPR ${detail.escrowAmount}` : ''}
                </p>
                <p className="mt-1 text-[11px] font-medium text-slate-500">The hire holds this student’s wage. Send the offer first.</p>
                <button
                  type="button"
                  disabled={busy || detail.statusName !== 'offered'}
                  onClick={() => hire.mutate(detail.id)}
                  className="mt-3 w-full cursor-pointer rounded-xl bg-brand-700 px-3 py-2 text-sm font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
                >
                  Confirm & Place in Escrow
                </button>
              </section>

              <p className="text-xs font-semibold text-slate-500">
                Search radius · {detail.radiusKm} km · {detail.hubName}
              </p>
              {notice && <p className="text-xs font-bold text-brand-700">{notice}</p>}
            </aside>
          )}
        </div>
      </main>
    </div>
  )
}
