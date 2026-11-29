import { Suspense, lazy, useState } from 'react'
import clsx from 'clsx'
import { AdminStatistics } from '../features/admin/components/AdminStatistics'
import { AdminReservationsTable } from '../features/admin/components/AdminReservationsTable'

// Kartice koje se redje koriste preuzimaju se tek kada ih administrator otvori.
const AdminPackages = lazy(() =>
  import('../features/admin/components/AdminPackages').then((m) => ({ default: m.AdminPackages })),
)
const AdminTimeSlots = lazy(() =>
  import('../features/admin/components/AdminTimeSlots').then((m) => ({ default: m.AdminTimeSlots })),
)
const AdminAuditLog = lazy(() =>
  import('../features/admin/components/AdminAuditLog').then((m) => ({ default: m.AdminAuditLog })),
)

function TabLoader() {
  return <div className="h-64 animate-pulse rounded-3xl bg-white shadow-sm shadow-navy/5" role="status" aria-label="Ucitavanje" />
}

const TABS = [
  { id: 'reservations', label: 'Rezervacije' },
  { id: 'packages', label: 'Paketi' },
  { id: 'timeslots', label: 'Termini' },
  { id: 'audit', label: 'Evidencija izmena' },
] as const

type TabId = (typeof TABS)[number]['id']

export function AdminDashboardPage() {
  const [tab, setTab] = useState<TabId>('reservations')

  return (
    <div className="mx-auto max-w-6xl px-4 py-10 sm:px-6">
      <h1 className="mb-6 text-3xl font-black text-ink">Administratorski pregled</h1>
      <AdminStatistics />

      <div className="mb-4 flex flex-wrap gap-2" role="tablist">
        {TABS.map((t) => (
          <button
            key={t.id}
            role="tab"
            aria-selected={tab === t.id}
            onClick={() => setTab(t.id)}
            className={clsx(
              'rounded-full border px-4 py-2 text-sm font-semibold transition-colors',
              tab === t.id ? 'border-purple bg-purple text-white' : 'border-border bg-white text-ink hover:border-purple',
            )}
          >
            {t.label}
          </button>
        ))}
      </div>

      <Suspense fallback={<TabLoader />}>
        <div key={tab} className="animate-fade-in">
          {tab === 'reservations' && <AdminReservationsTable />}
          {tab === 'packages' && <AdminPackages />}
          {tab === 'timeslots' && <AdminTimeSlots />}
          {tab === 'audit' && <AdminAuditLog />}
        </div>
      </Suspense>
    </div>
  )
}
