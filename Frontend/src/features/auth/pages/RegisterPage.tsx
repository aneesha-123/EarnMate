import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AuthHeader } from '../../../Components/layout/AuthHeader'
import { AuthFormCard } from '../components/AuthFormCard'
import { RoleToggle } from '../components/RoleToggle'
import { useMutation, useQuery } from '@tanstack/react-query'
import { register, readApiError, getColleges, getCourses, getSemesters, getBusinessCategories, getHubs } from '../../../services/authService'
import { validateRegister, type FieldError } from '../validation'
  type Role = 'student' | 'employer'

export function RegisterPage() {
    const [role, setRole] = useState<'student' | 'employer'>('student')
    const [fullName, setFullName] = useState('')
    const [email, setEmail] = useState('')
    const [phone, setPhone] = useState('')
    const [password, setPassword] = useState('')
    const [message, setMessage] = useState('')
    const[errors,setErrors] = useState<FieldError>({})
    const roleMode = role === 'student' ? 1 : 2

    //master datas
    const [collegeId, setCollegeId] = useState(0)
    const [courseId,setCourseId]  = useState(0)
    const [semesterId,setSemesterId] = useState(0)
    const [businessName, setBusinessName] = useState('')
    const [businessCategoryId, setBusinessCategoryId] = useState(0)
    const [hubId, setHubId] = useState(0)
    const [panNumber, setPanNumber] = useState('')
    const [ownerName, setOwnerName] = useState('')
    const [confirmPassword, setConfirmPassword] = useState('')
    const [acceptedTerms, setAcceptedTerms] = useState(false)

    const collegesQuery = useQuery({queryKey: ['colleges'], queryFn: getColleges, enabled: role === 'student'})
    const coursesQuery = useQuery({ queryKey: ['courses'], queryFn: getCourses, enabled: role === 'student'})
    const semesterQuery = useQuery({ queryKey: ['semester'], queryFn:getSemesters,enabled: role === 'student'})
    const categoriesQuery = useQuery({ queryKey: ['business-categories'], queryFn: getBusinessCategories, enabled: role === 'employer' })
    const hubsQuery = useQuery({ queryKey: ['hubs'], queryFn: getHubs, enabled: role === 'employer' })
    

    const registerMutation = useMutation({
    mutationFn: () =>
        register(
        fullName,
        collegeId,
        courseId,
        semesterId,
        businessName,
        businessCategoryId,
        hubId,
        panNumber,
        ownerName,
        acceptedTerms,
        email,
        phone || null,
        password,
        roleMode
        ),

    onSuccess: (data) => {
        setMessage(`Registered successfully. User id ${data.userId}`)
    },

    onError: (error) => {
               setMessage(readApiError(error))
    },
    })
  return (
    <div className="flex min-h-screen flex-col bg-surface font-sans text-slate-900">
      <AuthHeader />
      <main className="mx-auto grid w-full max-w-7xl flex-1 items-start gap-12 px-6 py-10 lg:grid-cols-12 lg:px-12">
         <section className="flex flex-col gap-6 lg:col-span-7">
  <div className="space-y-3">
    <span className="inline-flex rounded-full bg-brand-100 px-3 py-1 text-xs font-semibold text-brand-700">
      Collegiate Workforce Initiative • Kathmandu Valley
    </span>
    <h1 className="text-4xl font-extrabold tracking-tight lg:text-5xl">
      Begin your <span className="text-brand-600">debt-free</span> college journey.
    </h1>
    <p className="max-w-xl text-lg text-slate-600">
      Work flexible micro-shifts around your lecture routine across Kathmandu, Lalitpur, and Bhaktapur.
    </p>
  </div>

  <div className="grid gap-4 md:grid-cols-3">
    <article className="rounded-xl bg-white p-4 shadow-sm">
      <p className="text-sm font-bold">Zero Exam Clashes</p>
      <p className="mt-1 text-xs text-slate-500">
        Timetable sync blocks shifts during TU, KU, and Pokhara midterms and finals.
      </p>
    </article>
    <article className="rounded-xl bg-white p-4 shadow-sm">
      <p className="text-sm font-bold">Protected Wage Escrow</p>
      <p className="mt-1 text-xs text-slate-500">
        Pre-funded shifts paid to eSewa, Khalti, or bank after the shift is verified.
      </p>
    </article>
    <article className="rounded-xl bg-white p-4 shadow-sm">
      <p className="text-sm font-bold">Legal 20hr/wk Ceiling</p>
      <p className="mt-1 text-xs text-slate-500">
        Nepal Labor Act 2074 guardrails keep study hours protected during semester.
      </p>
    </article>
  </div>

  <div className="rounded-xl bg-brand-50 p-4">
    <p className="text-[11px] font-bold uppercase tracking-wider text-slate-500">
      Verified Student Roster from Top Campuses
    </p>
    <div className="mt-3 flex flex-wrap gap-2">
      {['IOE Pulchowk', 'Apex College', 'KUSOM Balkumari', 'Patan Multiple Campus', "St. Xavier's College", 'Amrit Science (ASCOL)'].map((campus) => (
        <span key={campus} className="rounded-lg bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 shadow-sm">
          {campus}
        </span>
      ))}
    </div>
  </div>

  <article className="flex flex-col gap-4 rounded-xl bg-white p-5 shadow-sm sm:flex-row sm:items-center">
    <div className="flex h-16 w-16 shrink-0 items-center justify-center rounded-full bg-brand-100 text-sm font-bold text-brand-700">
      AS
    </div>
    <div>
      <p className="text-sm italic text-slate-800">
        “I cover my rent in Sanepa and exam fees without missing a single engineering lab or tutorial session.”
      </p>
      <p className="mt-2 text-xs text-slate-500">
        <span className="font-bold text-slate-800">Aarav S.</span> • B.E. Electronics, Pulchowk Campus
      </p>
    </div>
  </article>

  <article className="flex items-center justify-between rounded-xl bg-white p-4 shadow-sm">
    <div className="flex items-center gap-3">
      <div className="flex -space-x-2">
        <span className="flex h-9 w-9 items-center justify-center rounded-full bg-brand-600 text-xs font-bold text-white">KU</span>
        <span className="flex h-9 w-9 items-center justify-center rounded-full bg-emerald-700 text-xs font-bold text-white">TU</span>
        <span className="flex h-9 w-9 items-center justify-center rounded-full bg-slate-600 text-xs font-bold text-white">PU</span>
      </div>
      <div>
        <p className="text-sm font-bold">1,420+ Active Scholars</p>
        <p className="text-xs text-slate-500">Working across 380 verified Kathmandu Valley outlets</p>
      </div>
    </div>
    <span className="hidden text-xs font-semibold text-brand-600 sm:inline">View Roster Map →</span>
  </article>

  <div className="rounded-xl bg-brand-50 p-4">
    <p className="text-[11px] font-bold uppercase tracking-wider text-slate-500">Academic Partners</p>
    <div className="mt-3 flex flex-wrap gap-2">
      {['TU Affiliated', 'KU Campuses', 'Pokhara University', '+2 HSEB Colleges'].map((partner) => (
        <span key={partner} className="rounded-lg bg-white px-3 py-1.5 text-xs font-semibold text-slate-700 shadow-sm">
          {partner}
        </span>
      ))}
    </div>
  </div>
</section>
        <div className="lg:col-span-5">
          <AuthFormCard
            title={role === 'student' ? 'Create scholar profile' : 'Register your business'}
            subtitle={role === 'student' ? 'Create your scholar profile' : 'Register your business'}
            submitLabel={registerMutation.isPending ? 'Creating Account...' : role === 'student' ? 'Register Student Profile ->' : 'Register Employer Account ->'}
            pending ={registerMutation.isPending}
            onSubmit={(event) =>  {
                    event.preventDefault()
                    setMessage('')

                    const nextErrors = validateRegister(email, phone, password, role, fullName, collegeId, courseId, semesterId, businessName, businessCategoryId, hubId, panNumber, ownerName, confirmPassword, acceptedTerms)
                    setErrors(nextErrors)
                    if(Object.keys(nextErrors).length > 0) return

                    registerMutation.mutate()
                }}
          >
            <RoleToggle role={role} onChange={setRole} />
            {role === 'student' && (
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Full name
              <input value={fullName}
                 onChange={(event) => setFullName(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900" placeholder="Aarav Sharma" />
              {errors.fullName && <p className="text-sm font-medium text-rose-600">{errors.fullName}</p>}
            </label>
            )}
            {role === 'employer' && (
              <>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  Business / store name
                  <input
                    value={businessName}
                    onChange={(event) => setBusinessName(event.target.value)}
                    className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900"
                    placeholder="Karma Coffee Roasters"
                  />
                  {errors.businessName && <p className="text-sm font-medium text-rose-600">{errors.businessName}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  Store category
                  <select
                    value={businessCategoryId}
                    onChange={(event) => setBusinessCategoryId(Number(event.target.value))}
                    disabled={categoriesQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans font-normal ${businessCategoryId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{categoriesQuery.isPending ? 'Loading categories...' : 'Select a category'}</option>
                    {categoriesQuery.data?.map((category) => (
                      <option key={category.id} value={category.id}>{category.name}</option>
                    ))}
                  </select>
                  {errors.category && <p className="text-sm font-medium text-rose-600">{errors.category}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  Valley branch / hub
                  <select
                    value={hubId}
                    onChange={(event) => setHubId(Number(event.target.value))}
                    disabled={hubsQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans font-normal ${hubId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{hubsQuery.isPending ? 'Loading hubs...' : 'Select a hub'}</option>
                    {hubsQuery.data?.map((hub) => (
                      <option key={hub.id} value={hub.id}>{hub.name}</option>
                    ))}
                  </select>
                  {errors.hub && <p className="text-sm font-medium text-rose-600">{errors.hub}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  Business PAN / VAT
                  <input
                    value={panNumber}
                    inputMode="numeric"
                    maxLength={9}
                    onChange={(event) => setPanNumber(event.target.value.replace(/\D/g, '').slice(0, 9))}
                    className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900"
                    placeholder="9 digits"
                  />
                  {errors.pan && <p className="text-sm font-medium text-rose-600">{errors.pan}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  Owner / manager name
                  <input
                    value={ownerName}
                    onChange={(event) => setOwnerName(event.target.value)}
                    className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900"
                    placeholder="Karma Wangdi"
                  />
                  {errors.ownerName && <p className="text-sm font-medium text-rose-600">{errors.ownerName}</p>}
                </label>
              </>
            )}
            {role === 'student' && (
              <>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  College
                  <select
                    value={collegeId}
                    onChange={(event) => setCollegeId(Number(event.target.value))}
                    disabled={collegesQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans font-normal ${collegeId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{collegesQuery.isPending ? 'Loading colleges...' : 'Select a college'}</option>
                    {collegesQuery.data?.map((college) => (
                      <option key={college.id} value={college.id}>{college.name}</option>
                    ))}
                  </select>
                  {errors.college && <p className="text-sm font-medium text-rose-600">{errors.college}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  Course
                  <select
                    value={courseId}
                    onChange={(event) => setCourseId(Number(event.target.value))}
                    disabled={coursesQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans font-normal ${courseId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{coursesQuery.isPending ? 'Loading courses...' : 'Select a course'}</option>
                    {coursesQuery.data?.map((course) => (
                      <option key={course.id} value={course.id}>{course.name}</option>
                    ))}
                  </select>
                  {errors.course && <p className="text-sm font-medium text-rose-600">{errors.course}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  Semester
                  <select
                    value={semesterId}
                    onChange={(event) => setSemesterId(Number(event.target.value))}
                    disabled={semesterQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans font-normal ${semesterId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{semesterQuery.isPending ? 'Loading semesters...' : 'Select a semester'}</option>
                    {semesterQuery.data?.map((semester) => (
                      <option key={semester.id} value={semester.id}>{semester.name}</option>
                    ))}
                  </select>
                  {errors.semester && <p className="text-sm font-medium text-rose-600">{errors.semester}</p>}
                </label>
              </>
            )}
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Email
              <input type="email"
                value={email}
                onChange={(event) => setEmail(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900" />
                  {errors.email && <p className="text-sm font-medium text-rose-600">{errors.email}</p>}
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Mobile
              <input value={phone}
                onChange={(event) => setPhone(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900" placeholder="98XXXXXXXX" />
                  {errors.phone && <p className="text-sm font-medium text-rose-600">{errors.phone}</p>}
            </label>
            <label className="block space-y-1.5 text-xs font-bold text-slate-700">
              Password
              <input type="password"
                value={password}
                onChange={(event) => setPassword(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900" />
                  {errors.password && <p className="text-sm font-medium text-rose-600">{errors.password}</p>}
            </label>
            {role === 'employer' && (
              <>
                <label className="block space-y-1.5 text-xs font-bold text-slate-700">
                  Confirm password
                  <input
                    type="password"
                    value={confirmPassword}
                    onChange={(event) => setConfirmPassword(event.target.value)}
                    className="w-full rounded-xl border border-slate-200 bg-white px-3 py-2.5 font-sans text-sm font-normal text-slate-900"
                  />
                  {errors.confirmPassword && <p className="text-sm font-medium text-rose-600">{errors.confirmPassword}</p>}
                </label>
                <label className="flex items-start gap-2 text-xs font-normal text-slate-600">
                  <input
                    type="checkbox"
                    checked={acceptedTerms}
                    onChange={(event) => setAcceptedTerms(event.target.checked)}
                    className="mt-0.5"
                  />
                  <span>I agree to provide fair hourly compensation compliant with Nepal Labor Act 2074.</span>
                </label>
                {errors.acceptedTerms && <p className="text-sm font-medium text-rose-600">{errors.acceptedTerms}</p>}
              </>
            )}
            {message && (
              <p className="text-sm font-medium text-rose-600">{message}</p>
            )}
            <p className="text-sm text-slate-500">
              Already registered? <Link to="/login" className="font-semibold text-brand-600">Sign in</Link>
            </p>
          </AuthFormCard>
        </div>
      </main>
    </div>
  )
}