import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AuthHeader } from '../../../Components/layout/AuthHeader'
import { AuthFormCard } from '../components/AuthFormCard'
import { RoleToggle } from '../components/RoleToggle'
import { useMutation, useQuery } from '@tanstack/react-query'
import { register, readApiError, getColleges, getCourses, getSemesters, getBusinessCategories, getHubs } from '../../../services/authService'
import { validateRegister, type FieldError } from '../validation'
import studentsHero from '../../../assets/students-hero-shaped.png'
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
  const benefits = [
    'Zero exam clash – routine guard',
    'Flexible hours – study friendly',
    'Verified shops – trusted & safe',
  ]

  return (
    <div className="flex min-h-screen flex-col overflow-x-hidden bg-surface text-slate-900">
      <AuthHeader />
      <main className="mx-auto grid w-full max-w-6xl flex-1 content-start items-start gap-6 px-5 py-4 sm:px-8 lg:grid-cols-[minmax(0,1fr)_minmax(240px,364px)] lg:gap-8 lg:px-10">
        <section id="about" className="grid min-w-0 items-center gap-3 lg:grid-cols-[minmax(0,1.15fr)_minmax(0,0.85fr)] lg:gap-0">
          <div className="min-w-0 rounded-none border-none bg-transparent shadow-none lg:-ml-16">
            <img
              src={studentsHero}
              alt="Students reviewing campus shifts together"
              className="block h-auto w-full max-h-72 rounded-none border-none bg-transparent object-contain object-left shadow-none sm:max-h-80 md:max-h-96 lg:max-h-[26rem]"
            />
          </div>
          <div className="relative z-10 min-w-0 space-y-3 text-left lg:-ml-6">
            <h1 className="text-left text-2xl font-extrabold leading-tight tracking-tight sm:text-[1.55rem] lg:text-[1.7rem]">
              <span className="block text-[#16324f]">Earn while you learn.</span>
              <span className="block text-brand-700">Clash-free shifts near your campus.</span>
            </h1>
            <p className="max-w-[17rem] pl-8 text-left text-sm leading-5 text-slate-600">
              Connect with verified local shops across the Kathmandu Valley.
            </p>
            <div className="space-y-3 pl-16 text-left">
              <ul className="space-y-2">
                {benefits.map((item) => (
                  <li key={item} className="flex items-center justify-start gap-2 text-sm font-medium text-slate-700">
                    <span className="flex h-4 w-4 shrink-0 items-center justify-center rounded-full bg-emerald-500 text-[9px] font-bold text-white">
                      ✓
                    </span>
                    {item}
                  </li>
                ))}
              </ul>
              <p className="font-script text-3xl leading-none text-brand-600">
                Your Skills. Our Community.
              </p>
            </div>
          </div>
        </section>

        <div className="mx-auto w-full min-w-0 max-w-[364px]">
          <AuthFormCard
            className="max-w-none"
            title={role === 'student' ? 'Create scholar profile' : 'Register your business'}
            subtitle={role === 'student' ? 'Create your scholar profile' : 'Register your business'}
            submitLabel={registerMutation.isPending ? 'Creating Account...' : role === 'student' ? 'Register Student Profile' : 'Register Employer Account'}
            pending ={registerMutation.isPending}
            onSubmit={(event) =>  {
                    event.preventDefault()
                    setMessage('')

                    const nextErrors = validateRegister(email, phone, password, role, fullName, collegeId, courseId, semesterId, businessName, businessCategoryId, hubId, panNumber, ownerName, acceptedTerms)
                    setErrors(nextErrors)
                    if(Object.keys(nextErrors).length > 0) return

                    registerMutation.mutate()
                }}
          >
            <RoleToggle role={role} onChange={setRole} />
            {role === 'student' && (
            <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
              Full name
              <input value={fullName}
                 onChange={(event) => setFullName(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none" placeholder="Aarav Sharma" />
              {errors.fullName && <p className="text-sm font-medium text-rose-600">{errors.fullName}</p>}
            </label>
            )}
            {role === 'employer' && (
              <>
                <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
                  Business / store name
                  <input
                    value={businessName}
                    onChange={(event) => setBusinessName(event.target.value)}
                    className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none"
                    placeholder="Karma Coffee Roasters"
                  />
                  {errors.businessName && <p className="text-sm font-medium text-rose-600">{errors.businessName}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
                  Store category
                  <select
                    value={businessCategoryId}
                    onChange={(event) => setBusinessCategoryId(Number(event.target.value))}
                    disabled={categoriesQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 font-sans font-normal outline-none ${businessCategoryId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{categoriesQuery.isPending ? 'Loading categories...' : 'Select a category'}</option>
                    {categoriesQuery.data?.map((category) => (
                      <option key={category.id} value={category.id}>{category.name}</option>
                    ))}
                  </select>
                  {errors.category && <p className="text-sm font-medium text-rose-600">{errors.category}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
                  Store Place
                  <select
                    value={hubId}
                    onChange={(event) => setHubId(Number(event.target.value))}
                    disabled={hubsQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 font-sans font-normal outline-none ${hubId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{hubsQuery.isPending ? 'Loading hubs...' : 'Select a hub'}</option>
                    {hubsQuery.data?.map((hub) => (
                      <option key={hub.id} value={hub.id}>{hub.name}</option>
                    ))}
                  </select>
                  {errors.hub && <p className="text-sm font-medium text-rose-600">{errors.hub}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
                  Business PAN / VAT
                  <input
                    value={panNumber}
                    inputMode="numeric"
                    maxLength={9}
                    onChange={(event) => setPanNumber(event.target.value.replace(/\D/g, '').slice(0, 9))}
                    className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none"
                    placeholder="9 digits"
                  />
                  {errors.pan && <p className="text-sm font-medium text-rose-600">{errors.pan}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
                  Owner / manager name
                  <input
                    value={ownerName}
                    onChange={(event) => setOwnerName(event.target.value)}
                    className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none"
                    placeholder="Karma Wangdi"
                  />
                  {errors.ownerName && <p className="text-sm font-medium text-rose-600">{errors.ownerName}</p>}
                </label>
              </>
            )}
            {role === 'student' && (
              <>
                <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
                  College
                  <select
                    value={collegeId}
                    onChange={(event) => setCollegeId(Number(event.target.value))}
                    disabled={collegesQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 font-sans font-normal outline-none ${collegeId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{collegesQuery.isPending ? 'Loading colleges...' : 'Select a college'}</option>
                    {collegesQuery.data?.map((college) => (
                      <option key={college.id} value={college.id}>{college.name}</option>
                    ))}
                  </select>
                  {errors.college && <p className="text-sm font-medium text-rose-600">{errors.college}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
                  Course
                  <select
                    value={courseId}
                    onChange={(event) => setCourseId(Number(event.target.value))}
                    disabled={coursesQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 font-sans font-normal outline-none ${courseId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
                  >
                    <option value={0}>{coursesQuery.isPending ? 'Loading courses...' : 'Select a course'}</option>
                    {coursesQuery.data?.map((course) => (
                      <option key={course.id} value={course.id}>{course.name}</option>
                    ))}
                  </select>
                  {errors.course && <p className="text-sm font-medium text-rose-600">{errors.course}</p>}
                </label>
                <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
                  Semester
                  <select
                    value={semesterId}
                    onChange={(event) => setSemesterId(Number(event.target.value))}
                    disabled={semesterQuery.isPending}
                    className={`w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 font-sans font-normal outline-none ${semesterId ? 'text-sm text-slate-900' : 'text-xs text-slate-400'}`}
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
            <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
              Email
              <input type="email"
                value={email}
                onChange={(event) => setEmail(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none" />
                  {errors.email && <p className="text-sm font-medium text-rose-600">{errors.email}</p>}
            </label>
            <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
              Mobile
              <input value={phone}
                onChange={(event) => setPhone(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none" placeholder="98XXXXXXXX" />
                  {errors.phone && <p className="text-sm font-medium text-rose-600">{errors.phone}</p>}
            </label>
            <label className="block space-y-1.5 text-xs font-semibold text-slate-600">
              Password
              <input type="password"
                value={password}
                onChange={(event) => setPassword(event.target.value)} className="w-full rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 text-sm text-slate-900 outline-none" />
                  {errors.password && <p className="text-sm font-medium text-rose-600">{errors.password}</p>}
            </label>
            {role === 'employer' && (
              <>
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
            <p className="text-xs text-slate-500">
              Already registered? <Link to="/login" className="font-semibold text-brand-700">Login</Link>
            </p>
          </AuthFormCard>
        </div>
      </main>
    </div>
  )
}