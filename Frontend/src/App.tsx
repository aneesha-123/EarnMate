import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom'
import { LoginPage } from './features/auth/pages/LoginPage'
import { RegisterPage } from './features/auth/pages/RegisterPage'
import { ForgotPasswordPage } from './features/auth/pages/ForgotPasswordPage'
import { VerifyOtpPage } from './features/auth/pages/VerifyOtpPage'
import { ResetPasswordPage } from './features/auth/pages/ResetPasswordPage'
import { StudentProfilePage } from './features/student/pages/StudentProfilePage'
import { StudentDashboardPage } from './features/student/pages/StudentDashboardPage'
import { SearchJobsPage } from './features/student/pages/SearchJobsPage'
import { StudentApplicationsPage } from './features/student/pages/StudentApplicationsPage'
import { StudentPayoutsPage } from './features/student/pages/StudentPayoutsPage'
import { StudentPayoutAccountPage } from './features/student/pages/StudentPayoutAccountPage'
import { EmployerLayout } from './features/employer/pages/EmployerLayout'
import { EmployerProfilePage } from './features/employer/pages/EmployerProfilePage'
import { EmployerDashboardPage } from './features/employer/pages/EmployerDashboardPage'
import { EmployerRosterPage } from './features/employer/pages/EmployerRosterPage'
import { EmployerSectionPage } from './features/employer/pages/EmployerSectionPage'
import { PostShiftPage } from './features/employer/pages/PostShiftPage'
import { EmployerShiftListPage } from './features/employer/pages/EmployerShiftListPage'
import { EditShiftPage } from './features/employer/pages/EditShiftPage'
import { EmployerCandidatesPage } from './features/employer/pages/EmployerCandidatesPage'
import { NotificationConnectionHost } from './features/notifications/NotificationConnectionHost'

function RequireAuth() {
  const token = localStorage.getItem('earnmate_token')
  if (!token) return <Navigate to="/login" replace />
  return (
    <>
      <NotificationConnectionHost />
      <Outlet />
    </>
  )
}
export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<Navigate to="/login" replace />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route path="/forgot-password/verify" element={<VerifyOtpPage />} />
        <Route path="/forgot-password/reset" element={<ResetPasswordPage />} />
        <Route element={<RequireAuth />}>
        <Route path="/studentProfile" element={<StudentProfilePage />} />
        <Route path="/student/dashboard" element={<StudentDashboardPage />} />
        <Route path="/student/jobs" element={<SearchJobsPage />} />
        <Route path="/student/applications" element={<StudentApplicationsPage />} />
        <Route path="/student/payouts" element={<StudentPayoutsPage />} />
        <Route path="/student/payout-account" element={<StudentPayoutAccountPage />} />
        <Route element={<EmployerLayout />}>
          <Route path="/employerProfile" element={<EmployerProfilePage />} />
          <Route path="/employer/dashboard" element={<EmployerDashboardPage />} />
          <Route path="/employer/post-shift" element={<PostShiftPage />} />
          <Route path="/employer/shifts" element={<EmployerShiftListPage />} />
          <Route path="/employer/shifts/:shiftId/edit" element={<EditShiftPage />} />
          <Route path="/employer/roster" element={<EmployerRosterPage />} />
          <Route path="/employer/candidates" element={<EmployerCandidatesPage />} />
          <Route path="/employer/escrow" element={<EmployerSectionPage title="Escrow Vault" />} />
        </Route>
        </Route>
      </Routes>
    </BrowserRouter>
  )
}