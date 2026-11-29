import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { adminReservationsApi } from '../../../api/endpoints/reservations'
import type { ApiError } from '../../../api/client'
import type { components } from '../../../api/generated/schema'
import { formatDate, formatPrice, formatStatus } from '../../../lib/formatters'
import { statusTone } from '../../../lib/status'
import { Badge } from '../../../components/ui/Badge'
import { Button } from '../../../components/ui/Button'

type ReservationDto = components['schemas']['ReservationDto']

const STATUS_OPTIONS = [
  { value: '', label: 'Svi statusi' },
  { value: 'PendingConfirmation', label: 'Ceka potvrdu' },
  { value: 'Confirmed', label: 'Potvrdjena' },
  { value: 'Completed', label: 'Odrzana' },
  { value: 'CancelledByClient', label: 'Otkazana (klijent)' },
  { value: 'CancelledByAdmin', label: 'Otkazana (igraonica)' },
  { value: 'AutoExpired', label: 'Istekla' },
]

const isActive = (status: string) => status === 'PendingConfirmation' || status === 'Confirmed'

export function AdminReservationsTable() {
  const [status, setStatus] = useState('')
  const [fromDate, setFromDate] = useState('')
  const [toDate, setToDate] = useState('')
  const [userFilter, setUserFilter] = useState<{ id: string; label: string } | null>(null)
  const [page, setPage] = useState(1)
  const queryClient = useQueryClient()

  const { data, isLoading } = useQuery({
    queryKey: ['admin-reservations', status, fromDate, toDate, userFilter?.id, page],
    queryFn: () =>
      adminReservationsApi.getAll({
        status: status || undefined,
        fromDate: fromDate || undefined,
        toDate: toDate || undefined,
        userId: userFilter?.id,
        page,
        pageSize: 10,
      }),
  })

  const refresh = () => {
    queryClient.invalidateQueries({ queryKey: ['admin-reservations'] })
    queryClient.invalidateQueries({ queryKey: ['admin-statistics'] })
    queryClient.invalidateQueries({ queryKey: ['availability'] })
  }

  const confirmMutation = useMutation<ReservationDto, ApiError, string>({
    mutationFn: (id) => adminReservationsApi.confirm(id),
    onSuccess: () => {
      refresh()
      toast.success('Dolazak je potvrdjen.')
    },
    onError: (error) => toast.error(error.detail ?? 'Potvrda nije uspela.'),
  })

  const cancelMutation = useMutation<unknown, ApiError, { id: string; reason?: string }>({
    mutationFn: ({ id, reason }) => adminReservationsApi.cancel(id, reason),
    onSuccess: () => {
      refresh()
      toast.success('Rezervacija je otkazana.')
    },
    onError: (error) => toast.error(error.detail ?? 'Otkazivanje nije uspelo.'),
  })

  const handleCancel = (r: ReservationDto) => {
    const reason = window.prompt(
      `Otkazivanje rezervacije ${r.reservationNumber}.
Razlog (nije obavezan; ako se unosi, najmanje 10 znakova):`,
    )
    if (reason === null) return
    cancelMutation.mutate({ id: r.id, reason: reason.trim() || undefined })
  }

  const actions = (r: ReservationDto) => (
    <div className="flex flex-wrap gap-2">
      {r.status === 'PendingConfirmation' && (
        <Button
          variant="secondary"
          className="px-3 py-1.5 text-xs"
          onClick={() => confirmMutation.mutate(r.id)}
          isLoading={confirmMutation.isPending && confirmMutation.variables === r.id}
        >
          Potvrdi dolazak
        </Button>
      )}
      {!userFilter && (
        <Button
          variant="ghost"
          className="px-3 py-1.5 text-xs"
          onClick={() => {
            setUserFilter({ id: r.userId, label: r.childName })
            setPage(1)
          }}
        >
          Sve od ovog klijenta
        </Button>
      )}
      {isActive(r.status) && (
        <Button
          variant="danger"
          className="px-3 py-1.5 text-xs"
          onClick={() => handleCancel(r)}
          isLoading={cancelMutation.isPending && cancelMutation.variables?.id === r.id}
        >
          Otkazi
        </Button>
      )}
    </div>
  )

  return (
    <div className="rounded-2xl border border-border bg-white p-5 shadow-sm">
      <div className="mb-4 flex flex-wrap items-end justify-between gap-3">
        <h3 className="text-lg font-bold text-ink">Sve rezervacije</h3>
        <div className="flex flex-wrap items-end gap-2 text-sm">
          <select
            value={status}
            onChange={(e) => {
              setStatus(e.target.value)
              setPage(1)
            }}
            className="rounded-lg border border-border px-3 py-2"
            aria-label="Status"
          >
            {STATUS_OPTIONS.map((opt) => (
              <option key={opt.value} value={opt.value}>
                {opt.label}
              </option>
            ))}
          </select>
          <label className="flex flex-col text-xs text-ink-soft">
            Od datuma
            <input
              type="date"
              value={fromDate}
              onChange={(e) => {
                setFromDate(e.target.value)
                setPage(1)
              }}
              className="rounded-lg border border-border px-3 py-2 text-sm text-ink"
            />
          </label>
          <label className="flex flex-col text-xs text-ink-soft">
            Do datuma
            <input
              type="date"
              value={toDate}
              onChange={(e) => {
                setToDate(e.target.value)
                setPage(1)
              }}
              className="rounded-lg border border-border px-3 py-2 text-sm text-ink"
            />
          </label>
          {(status || fromDate || toDate || userFilter) && (
            <Button
              variant="ghost"
              className="px-3 py-2 text-xs"
              onClick={() => {
                setStatus('')
                setFromDate('')
                setToDate('')
                setUserFilter(null)
                setPage(1)
              }}
            >
              Ponisti filtere
            </Button>
          )}
        </div>
      </div>

      {userFilter && (
        <p className="mb-3 rounded-xl bg-purple-light/40 px-4 py-2 text-sm text-ink">
          Prikazane su samo rezervacije klijenta koji je rezervisao proslavu za: <strong>{userFilter.label}</strong>{' '}
          <button className="ml-2 text-purple hover:underline" onClick={() => setUserFilter(null)}>
            ukloni filter
          </button>
        </p>
      )}

      {isLoading && <p className="py-6 text-center text-ink-soft">Ucitavanje...</p>}
      {!isLoading && data?.items.length === 0 && (
        <p className="py-6 text-center text-ink-soft">Nema rezervacija za izabrane filtere.</p>
      )}

      {/* na manjim ekranima rezervacije se prikazuju kao kartice */}
      <div className="flex flex-col gap-3 md:hidden">
        {data?.items.map((r) => (
          <div key={r.id} className="rounded-xl border border-border p-3 text-sm">
            <div className="mb-1 flex items-center justify-between gap-2">
              <span className="font-mono text-xs">{r.reservationNumber}</span>
              <Badge tone={statusTone(r.status)}>{formatStatus(r.status)}</Badge>
            </div>
            <p className="font-semibold text-ink">
              {formatDate(r.eventDate)} &middot; {r.timeSlotName}
            </p>
            <p className="mb-2 text-ink-soft">
              {r.childName} &middot; {r.packageName} &middot; {formatPrice(r.totalPrice)}
            </p>
            {actions(r)}
          </div>
        ))}
      </div>

      <div className="hidden overflow-x-auto md:block">
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-b border-border text-ink-soft">
              <th className="py-2 pr-3 font-semibold">Broj</th>
              <th className="py-2 pr-3 font-semibold">Datum</th>
              <th className="py-2 pr-3 font-semibold">Termin</th>
              <th className="py-2 pr-3 font-semibold">Dete</th>
              <th className="py-2 pr-3 font-semibold">Cena</th>
              <th className="py-2 pr-3 font-semibold">Status</th>
              <th className="py-2 pr-3 font-semibold">Akcije</th>
            </tr>
          </thead>
          <tbody>
            {data?.items.map((r) => (
              <tr key={r.id} className="border-b border-border/60">
                <td className="py-2.5 pr-3 font-mono text-xs">{r.reservationNumber}</td>
                <td className="py-2.5 pr-3">{formatDate(r.eventDate)}</td>
                <td className="py-2.5 pr-3">{r.timeSlotName}</td>
                <td className="py-2.5 pr-3">{r.childName}</td>
                <td className="py-2.5 pr-3">{formatPrice(r.totalPrice)}</td>
                <td className="py-2.5 pr-3">
                  <Badge tone={statusTone(r.status)}>{formatStatus(r.status)}</Badge>
                </td>
                <td className="py-2.5 pr-3">{actions(r)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {data && Number(data.totalPages) > 1 && (
        <div className="mt-4 flex items-center justify-center gap-3 text-sm">
          <button
            disabled={page <= 1}
            onClick={() => setPage((p) => p - 1)}
            className="rounded-full px-3 py-1 disabled:opacity-30"
          >
            &larr;
          </button>
          <span>
            Strana {data.page} od {data.totalPages}
          </span>
          <button
            disabled={page >= Number(data.totalPages)}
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
