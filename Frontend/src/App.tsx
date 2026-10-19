import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom'
import { LoginPage } from './features/auth/pages/LoginPage'
import { RegisterPage } from './features/auth/pages/RegisterPage'
import { StudentHomePage } from './features/student/pages/StudentHomePage'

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
        <Route element={<RequireAuth />}>
          <Route path="/home" element={<StudentHomePage />} />
        </Route>
      </Routes>
    </BrowserRouter>
  )
}