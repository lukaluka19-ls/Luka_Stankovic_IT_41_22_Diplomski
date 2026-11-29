import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { adminPackagesApi } from '../../../api/endpoints/admin'
import type { ApiError } from '../../../api/client'
import type { components } from '../../../api/generated/schema'
import { formatPackageType, formatPrice } from '../../../lib/formatters'
import { Badge } from '../../../components/ui/Badge'
import { Button } from '../../../components/ui/Button'
import { Input } from '../../../components/ui/Input'

type PackageDto = components['schemas']['PackageDto']
type UpdatePackageRequest = components['schemas']['UpdatePackageRequest']

export function AdminPackages() {
  const queryClient = useQueryClient()
  const { data: packages, isLoading } = useQuery({ queryKey: ['admin-packages'], queryFn: adminPackagesApi.getAll })
  const [editing, setEditing] = useState<string | null>(null)

  const update = useMutation<PackageDto, ApiError, { id: string; payload: UpdatePackageRequest }>({
    mutationFn: ({ id, payload }) => adminPackagesApi.update(id, payload),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin-packages'] })
      queryClient.invalidateQueries({ queryKey: ['packages'] })
      setEditing(null)
      toast.success('Paket je sacuvan.')
    },
    onError: (error) => toast.error(error.detail ?? 'Cuvanje nije uspelo.'),
  })

  return (
    <div className="rounded-2xl border border-border bg-white p-5 shadow-sm">
      <h3 className="mb-1 text-lg font-bold text-ink">Paketi</h3>
      <p className="mb-4 text-sm text-ink-soft">
        Izmena cene vazi samo za nove rezervacije. Vec napravljene rezervacije zadrzavaju obracunatu cenu.
      </p>

      {isLoading && <p className="text-ink-soft">Ucitavanje...</p>}

      <div className="flex flex-col gap-3">
        {packages?.map((pkg) =>
          editing === pkg.id ? (
            <PackageEditor
              key={pkg.id}
              pkg={pkg}
              isSaving={update.isPending}
              onCancel={() => setEditing(null)}
              onSave={(payload) => update.mutate({ id: pkg.id, payload })}
            />
          ) : (
            <div
              key={pkg.id}
              className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border p-4"
            >
              <div>
                <p className="font-bold text-ink">
                  {pkg.name} <span className="font-normal text-ink-soft">({formatPackageType(pkg.type)})</span>
                </p>
                <p className="text-sm text-ink-soft">
                  {formatPrice(pkg.basePrice)} + {formatPrice(pkg.pricePerChild)} po detetu
                </p>
              </div>
              <div className="flex items-center gap-3">
                <Badge tone={pkg.isActive ? 'success' : 'neutral'}>{pkg.isActive ? 'Aktivan' : 'Neaktivan'}</Badge>
                <Button variant="ghost" className="px-3 py-1.5 text-xs" onClick={() => setEditing(pkg.id)}>
                  Izmeni
                </Button>
              </div>
            </div>
          ),
        )}
      </div>
    </div>
  )
}

interface PackageEditorProps {
  pkg: PackageDto
  isSaving: boolean
  onSave: (payload: UpdatePackageRequest) => void
  onCancel: () => void
}

function PackageEditor({ pkg, isSaving, onSave, onCancel }: PackageEditorProps) {
  const [name, setName] = useState(pkg.name)
  const [description, setDescription] = useState(pkg.description)
  const [basePrice, setBasePrice] = useState(Number(pkg.basePrice))
  const [pricePerChild, setPricePerChild] = useState(Number(pkg.pricePerChild))
  const [isActive, setIsActive] = useState(pkg.isActive)

  return (
    <form
      className="flex flex-col gap-3 rounded-xl border border-purple p-4"
      onSubmit={(e) => {
        e.preventDefault()
        onSave({ name, description, basePrice, pricePerChild, isActive })
      }}
    >
      <Input label="Naziv" value={name} onChange={(e) => setName(e.target.value)} required />
      <label className="flex flex-col gap-1 text-left">
        <span className="text-sm font-medium text-ink">Opis</span>
        <textarea
          value={description}
          onChange={(e) => setDescription(e.target.value)}
          rows={3}
          maxLength={1000}
          required
          className="rounded-xl border border-border px-3.5 py-2.5 text-sm outline-none focus:border-purple"
        />
      </label>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <Input
          label="Osnovna cena (RSD)"
          type="number"
          min={0}
          value={basePrice}
          onChange={(e) => setBasePrice(Number(e.target.value))}
          required
        />
        <Input
          label="Cena po detetu (RSD)"
          type="number"
          min={0}
          value={pricePerChild}
          onChange={(e) => setPricePerChild(Number(e.target.value))}
          required
        />
      </div>
      <label className="flex items-center gap-2 text-sm text-ink">
        <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
        Paket je dostupan za rezervaciju
      </label>
      <div className="flex gap-2">
        <Button type="submit" isLoading={isSaving}>
          Sacuvaj
        </Button>
        <Button type="button" variant="ghost" onClick={onCancel}>
          Odustani
        </Button>
      </div>
    </form>
  )
}
