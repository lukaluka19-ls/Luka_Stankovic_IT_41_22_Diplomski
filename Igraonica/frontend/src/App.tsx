import { Suspense, lazy } from 'react'
import { Route, Routes, useLocation } from 'react-router-dom'
import { Header } from './components/layout/Header'
import { Footer } from './components/layout/Footer'
import { ProtectedRoute } from './components/layout/ProtectedRoute'
import { PageLoader } from './components/ui/PageLoader'
import { HomePage } from './pages/HomePage'

// Pocetna strana se ucitava odmah, a ostale tek kada korisnik ode na njih,
// pa je prvo ucitavanje aplikacije brze.
const GalleryPage = lazy(() => import('./pages/GalleryPage').then((m) => ({ default: m.GalleryPage })))
const BookingPage = lazy(() => import('./pages/BookingPage').then((m) => ({ default: m.BookingPage })))
const MyReservationsPage = lazy(() =>
  import('./pages/MyReservationsPage').then((m) => ({ default: m.MyReservationsPage })),
)
const AdminDashboardPage = lazy(() =>
  import('./pages/AdminDashboardPage').then((m) => ({ default: m.AdminDashboardPage })),
)
const LoginPage = lazy(() => import('./pages/LoginPage').then((m) => ({ default: m.LoginPage })))
const RegisterPage = lazy(() => import('./pages/RegisterPage').then((m) => ({ default: m.RegisterPage })))
const VerifyEmailPage = lazy(() => import('./pages/VerifyEmailPage').then((m) => ({ default: m.VerifyEmailPage })))
const ForgotPasswordPage = lazy(() =>
  import('./pages/ForgotPasswordPage').then((m) => ({ default: m.ForgotPasswordPage })),
)
const ResetPasswordPage = lazy(() => import('./pages/ResetPasswordPage').then((m) => ({ default: m.ResetPasswordPage })))

export default function App() {
  const location = useLocation()

  return (
    <div className="flex min-h-screen flex-col">
      <Header />
      <main className="flex-1">
        <Suspense fallback={<PageLoader />}>
          {/* kljuc pokrece blago pojavljivanje svake nove stranice */}
          <div key={location.pathname} className="animate-fade-in">
            <Routes>
              <Route path="/" element={<HomePage />} />
              <Route path="/galerija" element={<GalleryPage />} />
              <Route path="/zakazivanje" element={<BookingPage />} />
              <Route path="/prijava" element={<LoginPage />} />
              <Route path="/registracija" element={<RegisterPage />} />
              <Route path="/verify-email" element={<VerifyEmailPage />} />
              <Route path="/zaboravljena-lozinka" element={<ForgotPasswordPage />} />
              <Route path="/reset-password" element={<ResetPasswordPage />} />
              <Route
                path="/moje-rezervacije"
                element={
                  <ProtectedRoute requireRole="Client">
                    <MyReservationsPage />
                  </ProtectedRoute>
                }
              />
              <Route
                path="/admin"
                element={
                  <ProtectedRoute requireRole="Administrator">
                    <AdminDashboardPage />
                  </ProtectedRoute>
                }
              />
            </Routes>
          </div>
        </Suspense>
      </main>
      <Footer />
    </div>
  )
}
