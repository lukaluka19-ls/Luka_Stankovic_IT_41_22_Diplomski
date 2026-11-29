import { useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import toast from 'react-hot-toast'
import { authApi } from '../../../api/endpoints/auth'
import { Input } from '../../../components/ui/Input'
import { Button } from '../../../components/ui/Button'

interface ResendVerificationProps {
  initialEmail?: string
}

export function ResendVerification({ initialEmail = '' }: ResendVerificationProps) {
  const [email, setEmail] = useState(initialEmail)
  const resend = useMutation({
    mutationFn: (value: string) => authApi.resendVerification({ email: value }),
    onSuccess: () => toast.success('Ako nalog postoji i nije potvrdjen, poslali smo novu poruku.'),
    onError: () => toast.error('Slanje nije uspelo. Pokusajte ponovo.'),
  })

  return (
    <form
      className="flex flex-col gap-3"
      onSubmit={(e) => {
        e.preventDefault()
        resend.mutate(email)
      }}
    >
      <p className="text-sm text-ink-soft">Niste dobili poruku za potvrdu adrese? Posaljite je ponovo.</p>
      <Input
        label="Adresa elektronske poste"
        type="email"
        value={email}
        onChange={(e) => setEmail(e.target.value)}
        required
      />
      <Button type="submit" variant="ghost" isLoading={resend.isPending}>
        Posalji ponovo
      </Button>
    </form>
  )
}
