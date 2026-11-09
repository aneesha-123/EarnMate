import { useEffect, useState, type ReactNode } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { toDataURL } from 'qrcode'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { readApiError } from '../../../services/authService'
import {
  acceptOffer,
  getMyProfile,
  getStudentApplicationQr,
  getStudentApplications,
  type StudentApplicationListItem,
} from '../../../services/studentService'

const tabs = [
  { id: 'all', label: 'All Applications' },
  { id: 'review', label: 'Under Review' },
  { id: 'offered', label: 'Offer Received' },
  { id: 'hired', label: 'Hired' },
  { id: 'accepted', label: 'Offer Accepted' },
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

function statusLabel(statusName: string, acceptedAt: string | null) {
  if (statusName === 'review' || statusName === 'shortlisted') return 'Under Review'
  if (statusName === 'offered' && acceptedAt) return 'Offer Accepted'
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
  const [expandedId, setExpandedId] = useState<number | null>(null)
  const [reviewOfferId, setReviewOfferId] = useState<number | null>(null)
  const [offerError, setOfferError] = useState<{ id: number; message: string } | null>(null)
  const [qrOpenId, setQrOpenId] = useState<number | null>(null)
  const [qrImage, setQrImage] = useState('')
  const [qrError, setQrError] = useState('')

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

  const qrQuery = useQuery({
    queryKey: ['student-application-qr', qrOpenId],
    queryFn: () => getStudentApplicationQr(qrOpenId as number),
    enabled: qrOpenId != null,
  })

  useEffect(() => {
    const token = qrQuery.data?.token
    if (qrOpenId == null || !qrQuery.data?.generated || !token) {
      setQrImage('')
      return
    }
    let cancelled = false
    toDataURL(token, { width: 180, margin: 1 })
      .then((url) => {
        if (!cancelled) setQrImage(url)
      })
      .catch(() => {
        if (!cancelled) setQrError('QR code could not be drawn.')
      })
    return () => {
      cancelled = true
    }
  }, [qrOpenId, qrQuery.data?.generated, qrQuery.data?.token])

  useEffect(() => {
    if (qrQuery.isError) {
      setQrError(readApiError(qrQuery.error) || 'QR code could not be loaded.')
      return
    }
    if (qrQuery.isSuccess && !qrQuery.data.generated) {
      setQrError('')
      return
    }
    if (qrQuery.isSuccess) setQrError('')
  }, [qrQuery.isError, qrQuery.isSuccess, qrQuery.error, qrQuery.data])

  const accept = useMutation({
    mutationFn: acceptOffer,
    onSuccess: () => {
      setOfferError(null)
      setNotice('Offer accepted. Waiting for the shop to confirm the hire.')
      return queryClient.invalidateQueries({ queryKey: ['student-applications'] })
    },
    onError: (error, applicationId) => {
      setNotice('')
      setOfferError({ id: applicationId, message: readApiError(error) || 'Offer could not be accepted.' })
    },
  })

  const items = listQuery.data?.items ?? []
  const total = listQuery.data?.totalCount ?? 0
  const pageCount = Math.max(1, Math.ceil(total / pageSize))

  function soon(message: string) {
    setNotice(message)
  }

  function toggleQr(id: number) {
    if (qrOpenId === id) {
      setQrOpenId(null)
      setQrError('')
      setQrImage('')
      return
    }
    setQrError('')
    setQrImage('')
    setQrOpenId(id)
  }

  function renderCard(item: StudentApplicationListItem) {
    const step = pipelineStep(item.statusName)
    const hours = hoursLabel(item.startsAt, item.endsAt)
    const open = expandedId === item.id
    const reviewOpen = reviewOfferId === item.id
    const qrOpen = qrOpenId === item.id
    const accepting = accept.isPending && accept.variables === item.id
    const skills = item.skillNames.split(',').map((name) => name.trim()).filter(Boolean)
    const pay = paymentAmount(item.startsAt, item.endsAt, item.hourlyRateAmount)
    return (
      <article key={item.id} className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-lg font-extrabold">{item.roleName || 'Custom role'}</h2>
              <span className={`rounded-full px-2.5 py-0.5 text-[10px] font-bold ${statusTone(item.statusName)}`}>
                {statusLabel(item.statusName, item.acceptedAt)}
              </span>
            </div>
            <p className="mt-1 text-sm font-semibold text-slate-500">
              {item.businessName} · {item.hubName}
            </p>
          </div>
          <div className="text-right">
            <p className="text-xl font-extrabold text-brand-700">
              ₹ {item.hourlyRateAmount}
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
              Escrow Protected · ₹ {item.escrowAmount}
            </span>
          )}
        </div>

        {open && (
          <dl className="mt-4 grid gap-3 border-t border-slate-100 pt-4 sm:grid-cols-2">
            <Detail label="Shop" value={item.businessName} />
            <Detail label="Category" value={item.categoryName || 'Not listed'} />
            <Detail label="Location" value={`${item.hubName} · ${item.floorStation}`} />
            <Detail label="Radius" value={`${item.radiusKm} km`} />
            <Detail label="Shift" value={`${formatWhen(item.startsAt)} – ${formatWhen(item.endsAt)}`} />
            <Detail label="Hourly pay" value={`₹ ${item.hourlyRateAmount}/hr`} />
            <Detail label="Escrow" value={item.escrowAmount == null ? 'Not set' : `₹ ${item.escrowAmount}`} />
            <Detail label="Applied" value={formatWhen(item.appliedAt)} />
            <Detail label="Skills" value={skills.length ? skills.join(', ') : 'None listed'} />
          </dl>
        )}

        {item.statusName === 'offered' && (
          <div className="mt-4 rounded-2xl border border-emerald-100 bg-emerald-50 px-4 py-3">
            <p className="text-sm font-extrabold text-emerald-900">Official Shift Offer Ready</p>
            <p className="mt-1 text-xs font-semibold text-emerald-800">{item.businessName}</p>
            <button
              type="button"
              onClick={() => setReviewOfferId(reviewOpen ? null : item.id)}
              className="mt-3 cursor-pointer rounded-xl bg-emerald-700 px-3 py-2 text-xs font-bold text-white"
            >
              {reviewOpen ? 'Hide Details' : 'Review Offer'}
            </button>
            <div
              className={`grid transition-[grid-template-rows] duration-300 ease-out ${
                reviewOpen ? 'grid-rows-[1fr]' : 'grid-rows-[0fr]'
              }`}
            >
              <div className="min-h-0 overflow-hidden">
                <div className="grid gap-3 pt-4 sm:grid-cols-2">
                  <OfferFact icon="title" label="Shift title" value={item.roleName || 'Custom role'} />
                  <OfferFact icon="category" label="Job category" value={item.categoryName || 'Not listed'} />
                  <OfferFact icon="location" label="Location" value={`${item.hubName} · ${item.floorStation}`} />
                  <OfferFact icon="date" label="Shift date" value={formatDate(item.startsAt)} />
                  <OfferFact icon="time" label="Start time" value={formatTime(item.startsAt)} />
                  <OfferFact icon="time" label="End time" value={formatTime(item.endsAt)} />
                  <OfferFact icon="hours" label="Total working hours" value={workingHours(item.startsAt, item.endsAt) || 'Not listed'} />
                  <OfferFact
                    icon="payment"
                    label="Payment amount"
                    value={pay == null ? `₹ ${item.hourlyRateAmount}/hr` : `₹ ${pay.toLocaleString('en-IN')}`}
                  />
                  <OfferFact icon="shop" label="Employer / shop" value={item.businessName} />
                  <OfferFact icon="payment" label="Hourly pay" value={`₹ ${item.hourlyRateAmount}/hr`} />
                  {item.escrowAmount != null && (
                    <OfferFact icon="payment" label="Escrow" value={`₹ ${item.escrowAmount.toLocaleString('en-IN')}`} />
                  )}
                  <OfferFact icon="skills" label="Skills" value={skills.length ? skills.join(', ') : 'None listed'} />
                  {item.note && <OfferFact icon="note" label="Note" value={item.note} />}
                  {item.offeredAt && <OfferFact icon="date" label="Offer sent" value={formatWhen(item.offeredAt)} />}
                </div>
                {offerError?.id === item.id && (
                  <p className="mt-3 text-sm font-semibold text-rose-600">{offerError.message}</p>
                )}
                <button
                  type="button"
                  disabled={!!item.acceptedAt || accepting}
                  onClick={() => {
                    if (item.acceptedAt || accepting) return
                    setOfferError(null)
                    accept.mutate(item.id)
                  }}
                  className="mt-4 w-full cursor-pointer rounded-xl bg-emerald-700 px-3 py-2.5 text-sm font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
                >
                  {accepting ? 'Accepting...' : item.acceptedAt ? 'Offer accepted' : 'Accept Offer'}
                </button>
              </div>
            </div>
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
          </div>
        )}

        {item.statusName === 'hired' && (
          <p className="mt-4 text-sm font-semibold text-brand-700">
            Hired{item.hiredAt ? ` · ${formatWhen(item.hiredAt)}` : ''}. Wage is held in escrow for this shift.
          </p>
        )}

        <div className="mt-4 flex flex-wrap items-center gap-3">
          <button
            type="button"
            onClick={() => setExpandedId(open ? null : item.id)}
            className="cursor-pointer rounded-xl border border-sky-200 bg-sky-50 px-3 py-2 text-xs font-bold text-sky-700"
          >
            {open ? 'Hide Shop Details' : 'View Shop Details'}
          </button>
          {item.statusName === 'hired' && (
            <button
              type="button"
              disabled={qrOpen && qrQuery.isPending}
              onClick={() => toggleQr(item.id)}
              className="cursor-pointer rounded-xl border border-brand-600 bg-brand-600 px-3 py-2 text-xs font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
            >
              {qrOpen && qrQuery.isPending ? 'Loading...' : qrOpen ? 'Hide QR Code' : 'View QR Code'}
            </button>
          )}
          {showPipeline(item.statusName) && (
            <button
              type="button"
              onClick={() => soon('Withdraw is not available yet.')}
              className="cursor-pointer text-xs font-bold text-rose-600"
            >
              Withdraw Application
            </button>
          )}
        </div>

        {item.statusName === 'hired' && qrOpen && (
          <div className="mt-3 rounded-xl border border-brand-100 bg-brand-50 px-3 py-3 text-center">
            {qrQuery.isPending && (
              <p className="text-xs font-semibold text-slate-500">Loading QR code.</p>
            )}
            {qrError && <p className="text-xs font-semibold text-rose-600">{qrError}</p>}
            {!qrQuery.isPending && !qrError && qrQuery.data && !qrQuery.data.generated && (
              <p className="text-xs font-semibold text-slate-600">
                QR code is not ready yet. Wait for the shop to generate it.
              </p>
            )}
            {!qrQuery.isPending && !qrError && qrQuery.data?.generated && (
              <>
                {qrImage ? (
                  <img src={qrImage} alt="" className="mx-auto h-40 w-40" />
                ) : (
                  <p className="text-xs font-semibold text-slate-500">Preparing QR code.</p>
                )}
                <p className="mt-2 text-sm font-extrabold text-slate-900">
                  {qrQuery.data.studentName || profileQuery.data?.fullName || 'Student'}
                </p>
                <p className="text-xs font-semibold text-slate-500">
                  {qrQuery.data.shiftTitle || item.roleName || 'Shift'}
                </p>
              </>
            )}
          </div>
        )}
      </article>
    )
  }

  return (
    <div className="min-h-screen bg-surface font-sans text-slate-900">
      <AppHeader name={profileQuery.data?.fullName} />

      <main className="mx-auto max-w-[1440px] px-4 py-6 lg:px-6">
        <h1 className="text-3xl font-extrabold tracking-tight lg:text-4xl">My Applications</h1>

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

function formatDate(value: string) {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return value
  return date.toLocaleDateString(undefined, { weekday: 'short', month: 'short', day: 'numeric', year: 'numeric' })
}

function formatTime(value: string) {
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return value
  return date.toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })
}

function shiftHours(startsAt: string, endsAt: string) {
  const start = new Date(startsAt)
  const end = new Date(endsAt)
  if (Number.isNaN(start.getTime()) || Number.isNaN(end.getTime())) return null
  const hours = (end.getTime() - start.getTime()) / (1000 * 60 * 60)
  return hours > 0 ? hours : null
}

function workingHours(startsAt: string, endsAt: string) {
  const hours = shiftHours(startsAt, endsAt)
  if (hours == null) return ''
  const label = Number.isInteger(hours) ? String(hours) : hours.toFixed(1)
  return `${label} ${label === '1' ? 'hour' : 'hours'}`
}

function paymentAmount(startsAt: string, endsAt: string, hourlyRate: number) {
  const hours = shiftHours(startsAt, endsAt)
  if (hours == null) return null
  return Math.round(hours * hourlyRate)
}

function OfferFact({ icon, label, value }: { icon: OfferIconName; label: string; value: string }) {
  return (
    <div className="flex min-w-0 gap-2">
      <span className="mt-0.5 flex h-7 w-7 shrink-0 items-center justify-center rounded-lg bg-white text-emerald-700">
        <OfferIcon name={icon} />
      </span>
      <div className="min-w-0">
        <p className="text-[11px] font-bold uppercase tracking-wide text-emerald-800/70">{label}</p>
        <p className="mt-0.5 text-sm font-semibold text-emerald-950">{value}</p>
      </div>
    </div>
  )
}

type OfferIconName = 'title' | 'category' | 'location' | 'date' | 'time' | 'hours' | 'payment' | 'shop' | 'skills' | 'note'

function OfferIcon({ name }: { name: OfferIconName }) {
  const paths: Record<OfferIconName, ReactNode> = {
    title: <path d="M8 7V6a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v1M4 7h16v11a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V7z" />,
    category: <path d="M20 13l-7 7-9-9V4h7l9 9zM7.5 7.5h.01" />,
    location: <path d="M12 21s7-6.2 7-11a7 7 0 1 0-14 0c0 4.8 7 11 7 11zM12 10.5a1.5 1.5 0 1 0 0-3 1.5 1.5 0 0 0 0 3z" />,
    date: <path d="M7 3v3M17 3v3M4 8h16M6 5h12a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2z" />,
    time: <path d="M12 7v5l3 2M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18z" />,
    hours: <path d="M12 6v6l4 2M4 12a8 8 0 1 0 8-8" />,
    payment: <path d="M6 6h12a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2zM4 10h16" />,
    shop: <path d="M4 10l2-5h12l2 5M4 10h16v9a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1v-9zM9 20v-5h6v5" />,
    skills: <path d="M8 12l3 3 5-6M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18z" />,
    note: <path d="M6 4h9l3 3v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1zM14 4v4h4" />,
  }
  return (
    <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
      {paths[name]}
    </svg>
  )
}

function Detail({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-[11px] font-bold uppercase tracking-wide text-slate-400">{label}</dt>
      <dd className="mt-1 text-sm font-semibold text-slate-800">{value}</dd>
    </div>
  )
}
