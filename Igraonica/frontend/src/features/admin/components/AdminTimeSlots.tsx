import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { adminTimeSlotsApi } from '../../../api/endpoints/admin'
import type { ApiError } from '../../../api/client'
import type { components } from '../../../api/generated/schema'
import { Badge } from '../../../components/ui/Badge'
import { Button } from '../../../components/ui/Button'
import { Input } from '../../../components/ui/Input'

type TimeSlotDto = components['schemas']['TimeSlotDto']
type CreateTimeSlotRequest = components['schemas']['CreateTimeSlotRequest']

export function AdminTimeSlots() {
  const queryClient = useQueryClient()
  const { data: timeSlots, isLoading } = useQuery({ queryKey: ['admin-timeslots'], queryFn: adminTimeSlotsApi.getAll })

  const [name, setName] = useState('')
  const [startTime, setStartTime] = useState('10:00')
  const [endTime, setEndTime] = useState('12:00')

  const refresh = () => {
    queryClient.invalidateQueries({ queryKey: ['admin-timeslots'] })
    queryClient.invalidateQueries({ queryKey: ['timeslots'] })
  }

  const create = useMutation<TimeSlotDto, ApiError, CreateTimeSlotRequest>({
    mutationFn: adminTimeSlotsApi.create,
    onSuccess: () => {
      refresh()
      setName('')
      toast.success('Termin je dodat.')
    },
    onError: (error) => toast.error(error.detail ?? 'Dodavanje termina nije uspelo.'),
  })

  const toggle = useMutation<TimeSlotDto, ApiError, { id: string; isActive: boolean }>({
    mutationFn: ({ id, isActive }) => adminTimeSlotsApi.setActive(id, isActive),
    onSuccess: (slot) => {
      refresh()
      toast.success(slot.isActive ? 'Termin je ukljucen.' : 'Termin je iskljucen.')
    },
    onError: (error) => toast.error(error.detail ?? 'Izmena nije uspela.'),
  })

  const invalidRange = endTime <= startTime

  return (
    <div className="rounded-2xl border border-border bg-white p-5 shadow-sm">
      <h3 className="mb-1 text-lg font-bold text-ink">Termini</h3>
      <p className="mb-4 text-sm text-ink-soft">
        Iskljucen termin se vise ne nudi pri zakazivanju. Postojece rezervacije u tom terminu ostaju vazece.
      </p>

      {isLoading && <p className="text-ink-soft">Ucitavanje...</p>}

      <div className="mb-6 flex flex-col gap-2">
        {timeSlots
          ?.slice()
          .sort((a, b) => a.startTime.localeCompare(b.startTime))
          .map((slot) => (
            <div
              key={slot.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border px-4 py-3"
            >
              <div>
                <p className="font-semibold text-ink">{slot.name}</p>
                <p className="text-sm text-ink-soft">
                  {slot.startTime.slice(0, 5)}&ndash;{slot.endTime.slice(0, 5)}
                </p>
              </div>
              <div className="flex items-center gap-3">
                <Badge tone={slot.isActive ? 'success' : 'neutral'}>{slot.isActive ? 'Aktivan' : 'Iskljucen'}</Badge>
                <Button
                  variant={slot.isActive ? 'ghost' : 'secondary'}
                  className="px-3 py-1.5 text-xs"
                  isLoading={toggle.isPending && toggle.variables?.id === slot.id}
                  onClick={() => toggle.mutate({ id: slot.id, isActive: !slot.isActive })}
                >
                  {slot.isActive ? 'Iskljuci' : 'Ukljuci'}
                </Button>
              </div>
            </div>
          ))}
      </div>

      <form
        className="flex flex-col gap-3 rounded-xl bg-purple-light/30 p-4"
        onSubmit={(e) => {
          e.preventDefault()
          if (!invalidRange) create.mutate({ name, startTime: `${startTime}:00`, endTime: `${endTime}:00` })
        }}
      >
        <p className="text-sm font-semibold text-ink">Novi termin</p>
        <Input label="Naziv" value={name} onChange={(e) => setName(e.target.value)} placeholder="npr. Vecernji termin" required />
        <div className="grid grid-cols-2 gap-3">
          <Input label="Pocetak" type="time" value={startTime} onChange={(e) => setStartTime(e.target.value)} required />
          <Input
            label="Kraj"
            type="time"
            value={endTime}
            onChange={(e) => setEndTime(e.target.value)}
            error={invalidRange ? 'Kraj mora biti posle pocetka.' : undefined}
            required
          />
        </div>
        <Button type="submit" isLoading={create.isPending} disabled={invalidRange}>
          Dodaj termin
        </Button>
      </form>
    </div>
  )
}
