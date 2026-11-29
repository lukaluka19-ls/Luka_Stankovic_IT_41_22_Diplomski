import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { authApi } from '../api/endpoints/auth'
import { Card } from '../components/ui/Card'
import { Input } from '../components/ui/Input'
import { Button } from '../components/ui/Button'

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('')
  const forgot = useMutation({ mutationFn: (value: string) => authApi.forgotPassword({ email: value }) })

  return (
    <div className="mx-auto max-w-md px-4 py-16 sm:px-6">
      <Card>
        <h2 className="mb-2 text-xl font-bold text-ink">Zaboravljena lozinka</h2>

        {forgot.isSuccess ? (
          <p className="text-sm text-ink-soft">
            Ako nalog sa adresom <strong>{email}</strong> postoji, poslali smo poruku sa linkom za promenu lozinke.
            Link vazi jedan sat.
          </p>
        ) : (
          <form
            className="flex flex-col gap-4"
            onSubmit={(e) => {
              e.preventDefault()
              forgot.mutate(email)
            }}
          >
            <p className="text-sm text-ink-soft">
              Unesite adresu sa kojom ste se registrovali i poslacemo vam link za postavljanje nove lozinke.
            </p>
            <Input
              label="Adresa elektronske poste"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
            {forgot.isError && <p className="text-sm text-danger">Zahtev nije poslat. Pokusajte ponovo.</p>}
            <Button type="submit" isLoading={forgot.isPending}>
              Posalji link
            </Button>
          </form>
        )}

        <p className="mt-4 text-center text-sm">
          <Link to="/prijava" className="text-purple hover:underline">
            Nazad na prijavu
          </Link>
        </p>
      </Card>
    </div>
  )
}
