import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { AppHeader } from '../../../Components/layout/AppHeader'
import { getColleges, getCourses, getSemesters, readApiError, type LookupItem } from '../../../services/authService'
import {
  getMyProfile,
  updateMyProfile,
  type StudentProfile,
  type UpdateStudentProfile,
} from '../../../services/studentService'

const emptyDraft: UpdateStudentProfile = {
  fullName: '',
  collegeId: 0,
  courseId: 0,
  semesterId: 0,
}

function toDraft(profile: StudentProfile): UpdateStudentProfile {
  return {
    fullName: profile.fullName,
    collegeId: profile.collegeId,
    courseId: profile.courseId,
    semesterId: profile.semesterId,
  }
}

function hasChanges(draft: UpdateStudentProfile, profile: StudentProfile) {
  return (
    draft.fullName.trim() !== profile.fullName ||
    draft.collegeId !== profile.collegeId ||
    draft.courseId !== profile.courseId ||
    draft.semesterId !== profile.semesterId
  )
}

export function StudentProfilePage() {
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState(false)
  const [draft, setDraft] = useState<UpdateStudentProfile>(emptyDraft)
  const [notice, setNotice] = useState('')
  const profileQuery = useQuery({
    queryKey: ['student-profile'],
    queryFn: getMyProfile,
  })
  const collegesQuery = useQuery({
    queryKey: ['colleges'],
    queryFn: getColleges,
    enabled: editing,
  })
  const coursesQuery = useQuery({
    queryKey: ['courses'],
    queryFn: getCourses,
    enabled: editing,
  })
  const semestersQuery = useQuery({
    queryKey: ['semesters'],
    queryFn: getSemesters,
    enabled: editing,
  })

  const profile = profileQuery.data
  const changed = profile ? hasChanges(draft, profile) : false

  useEffect(() => {
    if (profile && !editing) setDraft(toDraft(profile))
  }, [profile, editing])

  const saveMutation = useMutation({
    mutationFn: () =>
      updateMyProfile({
        fullName: draft.fullName.trim(),
        collegeId: Number(draft.collegeId),
        courseId: Number(draft.courseId),
        semesterId: Number(draft.semesterId),
      }),
    onSuccess: (updated) => {
      queryClient.setQueryData(['student-profile'], updated)
      setDraft(toDraft(updated))
      setEditing(false)
      setNotice('')
    },
    onError: (error) => setNotice(readApiError(error)),
  })

  const shownName = editing ? draft.fullName : profile?.fullName
  const initials = shownName
    ?.split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('')
  const collegeLabel =
    collegesQuery.data?.find((item) => item.id === draft.collegeId)?.name ?? profile?.collegeName
  const courseLabel =
    coursesQuery.data?.find((item) => item.id === draft.courseId)?.name ?? profile?.courseName
  const semesterLabel =
    semestersQuery.data?.find((item) => item.id === draft.semesterId)?.name ?? profile?.semesterName

  function updateDraft(patch: Partial<UpdateStudentProfile>) {
    setDraft((current) => ({ ...current, ...patch }))
    setNotice('')
  }

  return (
    <div className="min-h-screen bg-surface font-sans text-slate-900">
      <AppHeader name={shownName} />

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
                    {courseLabel} • {semesterLabel} • {collegeLabel}
                  </p>
                </div>
              </section>

              <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
                <div className="flex items-start gap-3">
                  <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-brand-100 text-brand-700">
                    <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="1.8">
                      <circle cx="12" cy="8" r="3.2" />
                      <path d="M5 19.2c1.4-2.8 3.8-4.2 7-4.2s5.6 1.4 7 4.2" />
                    </svg>
                  </span>
                  <div>
                    <h2 className="font-sans text-base font-bold">Personal & Contact Credentials</h2>
                    <p className="mt-0.5 font-sans text-sm font-normal text-slate-500">
                      Information verified for local merchant communications
                    </p>
                  </div>
                </div>
                <div className="mt-5 grid gap-4 sm:grid-cols-2">
                  <TextField
                    label="Legal full name"
                    value={draft.fullName}
                    editing={editing}
                    onChange={(value) => updateDraft({ fullName: value })}
                  />
                  <TextField label="College email" value={profile.email ?? ''} editing={false} />
                  <TextField label="Phone / mobile" value={profile.phone ?? ''} editing={false} />
                </div>
              </section>

              <section className="rounded-3xl border border-slate-200 bg-white p-6 shadow-sm">
                <div className="flex items-start gap-3">
                  <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-brand-100 text-brand-700">
                    <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="1.8">
                      <path d="M4 10.5 12 4l8 6.5" />
                      <path d="M6 9.5V20h12V9.5" />
                      <path d="M10 20v-6h4v6" />
                    </svg>
                  </span>
                  <div>
                    <h2 className="font-sans text-base font-bold">Academic Institution & Zero-Clash Matrix</h2>
                    <p className="mt-0.5 font-sans text-sm font-normal text-slate-500">
                      Live timetable mapping locks work dispatches during scheduled lectures
                    </p>
                  </div>
                </div>
                <div className="mt-5 grid gap-4 sm:grid-cols-3">
                  <SelectField
                    label="Board / campus"
                    value={draft.collegeId}
                    editing={editing}
                    display={profile.collegeName}
                    options={collegesQuery.data ?? []}
                    loading={collegesQuery.isPending}
                    onChange={(value) => updateDraft({ collegeId: value })}
                  />
                  <SelectField
                    label="Enrolled program"
                    value={draft.courseId}
                    editing={editing}
                    display={profile.courseName}
                    options={coursesQuery.data ?? []}
                    loading={coursesQuery.isPending}
                    onChange={(value) => updateDraft({ courseId: value })}
                  />
                  <SelectField
                    label="Current standing"
                    value={draft.semesterId}
                    editing={editing}
                    display={profile.semesterName}
                    options={semestersQuery.data ?? []}
                    loading={semestersQuery.isPending}
                    onChange={(value) => updateDraft({ semesterId: value })}
                  />
                </div>
              </section>
            </div>
          )}
        </div>
      </main>
    </div>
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
