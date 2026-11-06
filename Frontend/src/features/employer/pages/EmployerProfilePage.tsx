import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getBusinessCategories, getHubs, readApiError, type LookupItem } from '../../../services/authService'
import {
  getMyEmployerProfile,
  updateMyEmployerProfile,
  type EmployerProfile,
  type UpdateEmployerProfile,
} from '../../../services/employerService'

const emptyDraft: UpdateEmployerProfile = {
  businessName: '',
  ownerName: '',
  businessCategoryId: 0,
  hubId: 0,
  panNumber: '',
  email: '',
  phone: '',
}

function toDraft(profile: EmployerProfile): UpdateEmployerProfile {
  return {
    businessName: profile.businessName,
    ownerName: profile.ownerName,
    businessCategoryId: profile.businessCategoryId,
    hubId: profile.hubId,
    panNumber: profile.panNumber,
    email: profile.email ?? '',
    phone: profile.phone ?? '',
  }
}

function hasChanges(draft: UpdateEmployerProfile, profile: EmployerProfile) {
  return (
    draft.businessName.trim() !== profile.businessName ||
    draft.ownerName.trim() !== profile.ownerName ||
    draft.businessCategoryId !== profile.businessCategoryId ||
    draft.hubId !== profile.hubId ||
    draft.panNumber.trim() !== profile.panNumber
  )
}

export function EmployerProfilePage() {
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState(false)
  const [draft, setDraft] = useState<UpdateEmployerProfile>(emptyDraft)
  const [notice, setNotice] = useState('')
  const profileQuery = useQuery({
    queryKey: ['employer-profile'],
    queryFn: getMyEmployerProfile,
  })
  const categoriesQuery = useQuery({
    queryKey: ['business-categories'],
    queryFn: getBusinessCategories,
    enabled: editing,
  })
  const hubsQuery = useQuery({
    queryKey: ['hubs'],
    queryFn: getHubs,
    enabled: editing,
  })

  const profile = profileQuery.data
  const changed = profile ? hasChanges(draft, profile) : false

  useEffect(() => {
    if (profile && !editing) setDraft(toDraft(profile))
  }, [profile, editing])

  const saveMutation = useMutation({
    mutationFn: () =>
      updateMyEmployerProfile({
        businessName: draft.businessName.trim(),
        ownerName: draft.ownerName.trim(),
        businessCategoryId: Number(draft.businessCategoryId),
        hubId: Number(draft.hubId),
        panNumber: draft.panNumber.trim(),
        email: (profile?.email ?? '').trim(),
        phone: (profile?.phone ?? '').trim(),
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData(['employer-profile'], updated)
      setDraft(toDraft(updated))
      setEditing(false)
      setNotice('')
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  const shownName = editing ? draft.businessName : profile?.businessName
  const initials = shownName
    ?.split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('')
  const categoryLabel =
    categoriesQuery.data?.find((item) => item.id === draft.businessCategoryId)?.name ??
    profile?.categoryName
  const hubLabel = hubsQuery.data?.find((item) => item.id === draft.hubId)?.name ?? profile?.hubName

  function updateDraft(patch: Partial<UpdateEmployerProfile>) {
    setDraft((current) => ({ ...current, ...patch }))
    setNotice('')
  }

  return (
    <main className="mx-auto max-w-5xl px-6 py-8">
      <div className="flex justify-end gap-3">
        <button
          type="button"
          disabled={!profile || saveMutation.isPending}
          onClick={() => {
            if (!profile) return
            setDraft(toDraft(profile))
            setNotice('')
            setEditing(true)
          }}
          className={`cursor-pointer rounded-xl px-4 py-2 text-sm font-bold disabled:cursor-not-allowed disabled:opacity-60 ${
            editing ? 'bg-brand-600 text-white' : 'border border-brand-600 text-brand-700'
          }`}
        >
          Edit
        </button>
        <button
          type="button"
          disabled={!editing || !changed || saveMutation.isPending}
          onClick={() => saveMutation.mutate()}
          className="cursor-pointer rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white disabled:cursor-not-allowed disabled:opacity-60"
        >
          {saveMutation.isPending ? 'Saving...' : 'Save'}
        </button>
      </div>
      <div className="mt-8">
        {profileQuery.isPending && <p className="text-sm text-slate-500">Loading profile...</p>}
        {profileQuery.isError && (
          <p className="text-sm font-medium text-rose-600">{readApiError(profileQuery.error)}</p>
        )}
        {notice && <p className="mb-4 text-sm font-medium text-rose-600">{notice}</p>}
        {profile && (
          <div className="space-y-6">
            <section className="flex items-center gap-4 rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
              <span className="flex h-16 w-16 items-center justify-center rounded-full bg-brand-100 text-lg font-extrabold text-brand-700">
                {initials}
              </span>
              <div>
                <h1 className="font-sans text-2xl font-bold tracking-tight">{shownName}</h1>
                <p className="mt-1 font-sans text-sm font-normal text-slate-500">
                  {categoryLabel} • {hubLabel}
                </p>
              </div>
            </section>

            <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
              <h2 className="font-sans text-base font-bold">Business</h2>
              <div className="mt-5 grid gap-4 sm:grid-cols-2">
                <TextField
                  label="Business / store name"
                  value={draft.businessName}
                  editing={editing}
                  onChange={(value) => updateDraft({ businessName: value })}
                />
                <TextField
                  label="Owner / manager"
                  value={draft.ownerName}
                  editing={editing}
                  onChange={(value) => updateDraft({ ownerName: value })}
                />
                <SelectField
                  label="Category"
                  value={draft.businessCategoryId}
                  editing={editing}
                  display={profile.categoryName}
                  options={categoriesQuery.data ?? []}
                  loading={categoriesQuery.isPending}
                  onChange={(value) => updateDraft({ businessCategoryId: value })}
                />
                <SelectField
                  label="Place"
                  value={draft.hubId}
                  editing={editing}
                  display={profile.hubName}
                  options={hubsQuery.data ?? []}
                  loading={hubsQuery.isPending}
                  onChange={(value) => updateDraft({ hubId: value })}
                />
                <TextField
                  label="PAN / VAT"
                  value={draft.panNumber}
                  editing={editing}
                  onChange={(value) => updateDraft({ panNumber: value.replace(/\D/g, '').slice(0, 9) })}
                />
              </div>
            </section>

            <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
              <h2 className="font-sans text-base font-bold">Contact</h2>
              <div className="mt-5 grid gap-4 sm:grid-cols-2">
                <TextField label="Email" value={profile.email ?? ''} editing={false} />
                <TextField label="Phone / mobile" value={profile.phone ?? ''} editing={false} />
              </div>
            </section>
          </div>
        )}
      </div>
    </main>
  )
}

function TextField({
  label,
  value,
  editing,
  onChange,
}: {
  label: string
  value: string
  editing: boolean
  onChange?: (value: string) => void
}) {
  return (
    <label className="block">
      <span className="font-sans text-xs font-medium text-slate-500">{label}</span>
      <input
        value={value}
        disabled={!editing}
        readOnly={!editing}
        onChange={(event) => onChange?.(event.target.value)}
        className="mt-1.5 w-full rounded-xl bg-slate-50 px-3 py-3 font-sans text-sm font-semibold text-slate-900 outline-none disabled:cursor-not-allowed disabled:text-slate-900"
      />
    </label>
  )
}

function SelectField({
  label,
  value,
  editing,
  display,
  options,
  loading,
  onChange,
}: {
  label: string
  value: number
  editing: boolean
  display: string
  options: LookupItem[]
  loading: boolean
  onChange: (value: number) => void
}) {
  return (
    <label className="block">
      <span className="font-sans text-xs font-medium text-slate-500">{label}</span>
      {editing ? (
        <select
          value={value}
          disabled={loading}
          onChange={(event) => onChange(Number(event.target.value))}
          className="mt-1.5 w-full rounded-xl bg-slate-50 px-3 py-3 font-sans text-sm font-semibold text-slate-900 outline-none"
        >
          <option value={0}>{loading ? 'Loading...' : `Select ${label.toLowerCase()}`}</option>
          {options.map((option) => (
            <option key={option.id} value={option.id}>
              {option.name}
            </option>
          ))}
        </select>
      ) : (
        <p className="mt-1.5 rounded-xl bg-slate-50 px-3 py-3 font-sans text-sm font-semibold text-slate-900">
          {display}
        </p>
      )}
    </label>
  )
}
