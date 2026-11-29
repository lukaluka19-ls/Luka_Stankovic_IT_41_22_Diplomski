import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { useLogin } from '../hooks/useAuthActions'
import { Input } from '../../../components/ui/Input'
import { Button } from '../../../components/ui/Button'
import { Card } from '../../../components/ui/Card'

export function LoginForm() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const login = useLogin()
  const navigate = useNavigate()

  return (
    <Card className="mx-auto max-w-md">
      <h2 className="mb-4 text-xl font-bold text-ink">Prijava</h2>
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault()
          login.mutate({ email, password }, { onSuccess: () => navigate('/') })
        }}
      >
        <Input
          label="Adresa elektronske poste"
          type="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          required
        />
        <Input
          label="Lozinka"
          type="password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          required
        />
        <Button type="submit" isLoading={login.isPending}>
          Prijavi se
        </Button>
      </form>
      <div className="mt-4 flex flex-wrap justify-between gap-2 text-sm">
        <Link to="/zaboravljena-lozinka" className="text-purple hover:underline">
          Zaboravili ste lozinku?
        </Link>
        <Link to="/registracija" className="text-purple hover:underline">
          Nemate nalog? Registrujte se
        </Link>
      </div>
    </Card>
  )
}
