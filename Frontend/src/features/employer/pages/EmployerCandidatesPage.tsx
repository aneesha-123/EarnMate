import { useEffect, useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toDataURL } from 'qrcode'
import {
  getColleges,
  isApiConflictError,
  readApiError,
} from '../../../services/authService'
import {
  declineCandidate,
  generateCandidateQr,
  getCandidate,
  getCandidateQr,
  getCandidates,
  hireCandidate,
  offerCandidate,
  shortlistCandidate,
  type CandidateListItem,
} from '../../../services/candidateService'
import {
  countAvailableFundedSlots,
  findAllocatedSlotForApplication,
  getPaymentsByShift,
} from '../../../services/paymentService'
import { formatShiftWhen } from '../../../utils/shiftSchedule'
import { paymentKeys } from '../paymentKeys'

const tabs = [
  { id: 'all', label: 'All Candidates' },
  { id: 'review', label: 'Needs Review' },
  { id: 'shortlisted', label: 'Shortlisted' },
  { id: 'offered', label: 'Offered' },
  { id: 'interview', label: 'Interviews' },
  { id: 'hired', label: 'Hired' },
  { id: 'accepted', label: 'Accepted' },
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

function formatShiftSlot(value: string) {
  return formatShiftWhen(value)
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
  const [cardPanel, setCardPanel] = useState<{ id: number; panel: 'candidate' | 'shift' } | null>(null)
  const [qrOpen, setQrOpen] = useState(false)
  const [qrError, setQrError] = useState('')
  const [qrMessage, setQrMessage] = useState('')
  const [qrImage, setQrImage] = useState('')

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
  const hiredSelected = detailQuery.data?.statusName === 'hired' && detailQuery.data.id === selectedId
  const shiftIdForPayments = detailQuery.data?.shiftId
  const paymentsQuery = useQuery({
    queryKey: paymentKeys.byShift(shiftIdForPayments ?? 0),
    queryFn: () => getPaymentsByShift(shiftIdForPayments as number),
    enabled: shiftIdForPayments != null && shiftIdForPayments > 0,
  })
  const availableFundedSlots = useMemo(
    () => countAvailableFundedSlots(paymentsQuery.data ?? []),
    [paymentsQuery.data],
  )
  const allocatedPayment = useMemo(() => {
    if (selectedId == null) return undefined
    return findAllocatedSlotForApplication(paymentsQuery.data ?? [], selectedId)
  }, [paymentsQuery.data, selectedId])
  //Fetches and caches QR data
  const qrQuery = useQuery({
    queryKey: ['candidate-qr', selectedId],
    queryFn: () => getCandidateQr(selectedId as number),
    enabled: selectedId != null && hiredSelected,
  })

  useEffect(() => {
    setQrOpen(false)
    setQrError('')
    setQrMessage('')
    setQrImage('')
  }, [selectedId])

  function refresh() {
    return Promise.all([
      queryClient.invalidateQueries({ queryKey: ['employer-candidates'] }),
      queryClient.invalidateQueries({ queryKey: ['employer-candidate'] }),
      queryClient.invalidateQueries({ queryKey: ['employer-shifts'] }),
      queryClient.invalidateQueries({ queryKey: paymentKeys.all }),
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
    onSuccess: (result) => {
      const slotText =
        result.slotNumber != null ? ` · slot ${result.slotNumber}` : ''
      const paymentText =
        result.paymentId != null ? ` · payment #${result.paymentId}` : ''
      return onSaved(
        `Hired and funded slot allocated${slotText}${paymentText}${
          result.escrowAmount != null ? ` · ₹ ${result.escrowAmount}` : ''
        }.`,
      )
    },
    onError: (error) => {
      setNotice(
        isApiConflictError(error)
          ? readApiError(error) ||
              'Hiring conflicts with current shift or payment allocation. Refresh and try again.'
          : readApiError(error),
      )
    },
  })
  const generateQr = useMutation({
    mutationFn: () => generateCandidateQr(selectedId as number),
    onSuccess: (result) => {
      setQrError('')
      setQrMessage(result.created ? 'QR code generated.' : 'QR code is ready.')
      setQrOpen(true)
      queryClient.setQueryData(['candidate-qr', selectedId], result)
    },
    onError: (error) => {
      setQrMessage('')
      setQrError(readApiError(error) || 'QR code could not be generated.')
    },
  })
  const decline = useMutation({
    mutationFn: declineCandidate,
    onSuccess: () => onSaved('Candidate declined.'),
    onError: (error) => setNotice(readApiError(error)),
  })
  const busy = shortlist.isPending || offer.isPending || hire.isPending || decline.isPending || generateQr.isPending
  const detail = detailQuery.data
  const qrToken = qrQuery.data?.token

  useEffect(() => {
    if (!qrOpen || !qrToken) {
      setQrImage('')
      return
    }
    let cancelled = false
    toDataURL(qrToken, { width: 180, margin: 1 })
      .then((url) => {
        if (!cancelled) setQrImage(url)
      })
      .catch(() => {
        if (!cancelled) setQrError('QR code could not be drawn.')
      })
    return () => {
      cancelled = true
    }
  }, [qrOpen, qrToken])

  function sendOffer(person: CandidateListItem) {
    offer.mutate({ id: person.id, shiftId: person.shiftId })
  }

  function toggleCard(id: number, panel: 'candidate' | 'shift') {
    setCardPanel((current) => (current?.id === id && current.panel === panel ? null : { id, panel }))
    if (panel === 'shift') setSelectedId(id)
  }

  return (
    <div className="font-sans text-slate-900">
      <main className="mx-auto max-w-[1440px] px-4 py-6 lg:px-6">
        <div>
          <h1 className="text-3xl font-extrabold tracking-tight">Review Student Candidates</h1>
          <p className="mt-2 max-w-3xl text-sm font-medium text-slate-500">
            Review students who applied to your published shifts, send a shift offer, and place the wage in escrow when you confirm the hire.
          </p>
        </div>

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
                const offerLabel =
                  person.statusName === 'accepted'
                    ? 'Offer accepted'
                    : person.statusName === 'offered'
                      ? 'Offer sent'
                      : person.statusName === 'shortlisted'
                        ? 'Send Shift Offer'
                        : 'Instant Shift Invite'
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
                        {formatShiftSlot(person.startsAt)} – {formatShiftSlot(person.endsAt)} · ₹ {person.hourlyRateAmount}/hr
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
                    <div className="mt-3 flex flex-wrap gap-2">
                      <button
                        type="button"
                        onClick={() => toggleCard(person.id, 'candidate')}
                        className={`inline-flex cursor-pointer items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-bold ${
                          cardPanel?.id === person.id && cardPanel.panel === 'candidate'
                            ? 'border-brand-600 bg-brand-600 text-white'
                            : 'border-sky-200 bg-sky-50 text-sky-800 hover:border-sky-400'
                        }`}
                      >
                        <PanelIcon kind="candidate" />
                        {cardPanel?.id === person.id && cardPanel.panel === 'candidate' ? 'Hide candidate details' : 'Candidate details'}
                      </button>
                      <button
                        type="button"
                        onClick={() => toggleCard(person.id, 'shift')}
                        className={`inline-flex cursor-pointer items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-bold ${
                          cardPanel?.id === person.id && cardPanel.panel === 'shift'
                            ? 'border-brand-600 bg-brand-600 text-white'
                            : 'border-amber-200 bg-amber-50 text-amber-800 hover:border-amber-400'
                        }`}
                      >
                        <PanelIcon kind="shift" />
                        {cardPanel?.id === person.id && cardPanel.panel === 'shift' ? 'Hide shift details' : 'Shift details'}
                      </button>
                    </div>
                    {cardPanel?.id === person.id && cardPanel.panel === 'candidate' && (
                      <dl className="mt-3 grid gap-3 border-t border-slate-100 pt-3 sm:grid-cols-2">
                        <Fact label="Name" value={person.fullName} />
                        <Fact label="Status" value={person.statusName} />
                        <Fact label="College" value={person.collegeName} />
                        <Fact label="Course" value={person.courseName} />
                        <Fact label="Semester" value={person.semesterName} />
                        <Fact label="Applied" value={formatWhen(person.appliedAt)} />
                        {person.acceptedAt && <Fact label="Accepted" value={formatWhen(person.acceptedAt)} />}
                        {person.note && <Fact label="Note" value={person.note} />}
                      </dl>
                    )}
                    {cardPanel?.id === person.id && cardPanel.panel === 'shift' && (
                      <dl className="mt-3 grid gap-3 border-t border-slate-100 pt-3 sm:grid-cols-2">
                        <Fact label="Shift" value={person.roleName || 'Custom role'} />
                        <Fact label="Shop" value={detail?.id === person.id ? detail.businessName : 'Loading shop'} />
                        <Fact
                          label="Location"
                          value={
                            detail?.id === person.id
                              ? `${detail.hubName} · ${detail.floorStation}`
                              : 'Loading location'
                          }
                        />
                        <Fact label="Starts" value={formatShiftSlot(person.startsAt)} />
                        <Fact label="Ends" value={formatShiftSlot(person.endsAt)} />
                        <Fact label="Hourly pay" value={`₹ ${person.hourlyRateAmount}/hr`} />
                        <Fact
                          label="Escrow"
                          value={
                            detail?.id === person.id
                              ? detail.escrowAmount == null
                                ? 'Not set'
                                : `₹ ${detail.escrowAmount}`
                              : 'Loading escrow'
                          }
                        />
                        <Fact
                          label="Radius"
                          value={detail?.id === person.id ? `${detail.radiusKm} km` : 'Loading radius'}
                        />
                        <Fact label="Skills" value={skills.length ? skills.join(', ') : 'None listed'} />
                      </dl>
                    )}
                    <div className="mt-4 flex flex-wrap gap-2">
                      <button
                        type="button"
                        disabled={busy || person.statusName === 'offered' || person.statusName === 'accepted' || person.statusName === 'hired'}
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
                    {formatShiftSlot(detail.startsAt)} – {formatShiftSlot(detail.endsAt)}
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
                  {detail.roleName || 'Shift'} · ₹ {detail.hourlyRateAmount}/hr
                  {detail.escrowAmount != null ? ` · shift budget ₹ ${detail.escrowAmount}` : ''}
                </p>
                <p className="mt-1 text-[11px] font-medium text-slate-500">
                  {detail.acceptedAt
                    ? 'The student accepted this offer. Confirm allocates one funded payment slot to this hire (not a payout).'
                    : 'This stays off until the student accepts the offer.'}
                </p>
                {detail.statusName === 'hired' && allocatedPayment ? (
                  <p className="mt-2 text-xs font-bold text-emerald-800">
                    Allocated slot {allocatedPayment.slotNumber} · payment #{allocatedPayment.id}
                  </p>
                ) : (
                  <p
                    className={`mt-2 text-xs font-bold ${
                      availableFundedSlots > 0 ? 'text-emerald-800' : 'text-rose-700'
                    }`}
                  >
                    {paymentsQuery.isPending
                      ? 'Checking funded slots…'
                      : availableFundedSlots > 0
                        ? `${availableFundedSlots} funded slot${availableFundedSlots === 1 ? '' : 's'} available for hire.`
                        : 'No available funded slot — hire is blocked until a free Funded payment exists.'}
                  </p>
                )}
                <button
                  type="button"
                  disabled={
                    busy ||
                    hire.isPending ||
                    (detail.statusName !== 'offered' && detail.statusName !== 'accepted') ||
                    !detail.acceptedAt ||
                    availableFundedSlots <= 0
                  }
                  onClick={() => hire.mutate(detail.id)}
                  className="mt-3 w-full cursor-pointer rounded-xl bg-brand-700 px-3 py-2 text-sm font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
                >
                  {hire.isPending ? 'Hiring…' : 'Confirm & Place in Escrow'}
                </button>
                {detail.statusName === 'hired' && (
                  <>
                    <button
                      type="button"
                      disabled={generateQr.isPending || qrQuery.isPending}
                      onClick={() => {
                        if (qrQuery.data?.generated) {
                          setQrError('')
                          setQrMessage('QR code is ready.')
                          setQrOpen(true)
                          return
                        }
                        generateQr.mutate()
                      }}
                      className="mt-2 w-full cursor-pointer rounded-xl border border-brand-700 bg-white px-3 py-2 text-sm font-bold text-brand-700 disabled:cursor-not-allowed disabled:opacity-60"
                    >
                      {generateQr.isPending ? 'Generating...' : qrQuery.data?.generated ? 'View QR' : 'Generate QR'}
                    </button>
                    {qrError && <p className="mt-2 text-xs font-semibold text-rose-600">{qrError}</p>}
                    {qrMessage && <p className="mt-2 text-xs font-semibold text-brand-700">{qrMessage}</p>}
                    {qrOpen && qrQuery.data?.generated && (
                      <div className="mt-3 rounded-xl bg-white px-3 py-3 text-center">
                        {qrImage ? (
                          <img src={qrImage} alt="" className="mx-auto h-40 w-40" />
                        ) : (
                          <p className="text-xs font-semibold text-slate-500">Preparing QR code.</p>
                        )}
                        <p className="mt-2 text-sm font-extrabold text-slate-900">{qrQuery.data.studentName || detail.fullName}</p>
                        <p className="text-xs font-semibold text-slate-500">{qrQuery.data.shiftTitle || detail.roleName || 'Shift'}</p>
                      </div>
                    )}
                  </>
                )}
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

function PanelIcon({ kind }: { kind: 'candidate' | 'shift' }) {
  const candidate = kind === 'candidate'
  return (
    <span
      className={`flex h-5 w-5 items-center justify-center rounded-full ${
        candidate ? 'bg-sky-500 text-white' : 'bg-amber-500 text-white'
      }`}
    >
      <svg viewBox="0 0 24 24" className="h-3 w-3" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round">
        {candidate ? (
          <>
            <circle cx="12" cy="8" r="3" />
            <path d="M5 19c1.2-3 3.6-4.5 7-4.5S17.8 16 19 19" />
          </>
        ) : (
          <>
            <rect x="4" y="5" width="16" height="15" rx="2" />
            <path d="M8 3v4M16 3v4M4 10h16" />
          </>
        )}
      </svg>
    </span>
  )
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-[11px] font-bold uppercase tracking-wide text-slate-400">{label}</dt>
      <dd className="mt-1 text-sm font-semibold text-slate-800">{value}</dd>
    </div>
  )
}
