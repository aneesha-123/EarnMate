import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom'
import { LoginPage } from './features/auth/pages/LoginPage'
import { RegisterPage } from './features/auth/pages/RegisterPage'
import { ForgotPasswordPage } from './features/auth/pages/ForgotPasswordPage'
import { StudentProfilePage } from './features/student/pages/StudentProfilePage'
import { SearchJobsPage } from './features/student/pages/SearchJobsPage'
import { StudentApplicationsPage } from './features/student/pages/StudentApplicationsPage'
import { EmployerLayout } from './features/employer/pages/EmployerLayout'
import { EmployerProfilePage } from './features/employer/pages/EmployerProfilePage'
import { EmployerSectionPage } from './features/employer/pages/EmployerSectionPage'
import { PostShiftPage } from './features/employer/pages/PostShiftPage'
import { EmployerCandidatesPage } from './features/employer/pages/EmployerCandidatesPage'
function RequireAuth() {
  const token = localStorage.getItem('earnmate_token')
  if (!token) return <Navigate to="/login" replace />
  return <Outlet />
}
export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<Navigate to="/login" replace />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route element={<RequireAuth />}>
        <Route path="/studentProfile" element={<StudentProfilePage />} />
        <Route path="/student/jobs" element={<SearchJobsPage />} />
        <Route path="/student/applications" element={<StudentApplicationsPage />} />
        <Route element={<EmployerLayout />}>
          <Route path="/employerProfile" element={<EmployerProfilePage />} />
          <Route path="/employer/dashboard" element={<EmployerSectionPage title="Dashboard" />} />
          <Route path="/employer/post-shift" element={<PostShiftPage />} />
          <Route path="/employer/roster" element={<EmployerSectionPage title="Manage Roster" />} />
          <Route path="/employer/candidates" element={<EmployerCandidatesPage />} />
          <Route path="/employer/messages" element={<EmployerSectionPage title="Messages" />} />
          <Route path="/employer/escrow" element={<EmployerSectionPage title="Escrow Vault" />} />
        </Route>
        </Route>
      </Routes>
    </BrowserRouter>
  )
}