import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { adminAuditLogsApi } from '../../../api/endpoints/admin'
import { formatDateTime } from '../../../lib/formatters'

const ACTION_LABELS: Record<string, string> = {
  CreateReservation: 'Kreirana rezervacija',
  CancelReservationByClient: 'Otkazao klijent',
  CancelReservationByAdmin: 'Otkazao administrator',
  ConfirmReservationArrival: 'Potvrdjen dolazak',
  AutoExpireReservation: 'Automatski ponistena',
  UpdatePackage: 'Izmenjen paket',
  CreateTimeSlot: 'Dodat termin',
  ActivateTimeSlot: 'Ukljucen termin',
  DeactivateTimeSlot: 'Iskljucen termin',
}

export function AdminAuditLog() {
  const [page, setPage] = useState(1)
  const { data, isLoading } = useQuery({
    queryKey: ['admin-audit-logs', page],
    queryFn: () => adminAuditLogsApi.getAll(page, 15),
  })

  const totalPages = Number(data?.totalPages ?? 1)

  return (
    <div className="rounded-2xl border border-border bg-white p-5 shadow-sm">
      <h3 className="mb-4 text-lg font-bold text-ink">Evidencija izmena</h3>

      {isLoading && <p className="text-ink-soft">Ucitavanje...</p>}
      {!isLoading && data?.items.length === 0 && <p className="text-ink-soft">Jos nema zabelezenih izmena.</p>}

      <ul className="divide-y divide-border/60">
        {data?.items.map((log) => (
          <li key={log.id} className="flex flex-col gap-1 py-3 text-sm sm:flex-row sm:items-start sm:gap-4">
            <span className="shrink-0 font-mono text-xs text-ink-soft sm:w-40">{formatDateTime(log.timestamp)}</span>
            <div className="min-w-0 flex-1">
              <p className="font-semibold text-ink">{ACTION_LABELS[log.action] ?? log.action}</p>
              <p className="truncate text-xs text-ink-soft" title={log.details}>
                {log.entityName} &middot; korisnik {log.userId.slice(0, 8)} &middot; {log.details}
              </p>
            </div>
          </li>
        ))}
      </ul>

      {totalPages > 1 && (
        <div className="mt-4 flex items-center justify-center gap-3 text-sm">
          <button
            disabled={page <= 1}
            onClick={() => setPage((p) => p - 1)}
            className="rounded-full px-3 py-1 disabled:opacity-30"
          >
            &larr;
          </button>
          <span>
            Strana {page} od {totalPages}
          </span>
          <button
            disabled={page >= totalPages}
            onClick={() => setPage((p) => p + 1)}
            className="rounded-full px-3 py-1 disabled:opacity-30"
          >
            &rarr;
          </button>
        </div>
      )}
    </div>
  )
}
