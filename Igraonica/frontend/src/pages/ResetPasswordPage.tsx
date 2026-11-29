import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { useMutation } from '@tanstack/react-query'
import { authApi } from '../api/endpoints/auth'
import type { ApiError } from '../api/client'
import { Card } from '../components/ui/Card'
import { Input } from '../components/ui/Input'
import { Button } from '../components/ui/Button'

export function ResetPasswordPage() {
  const [searchParams] = useSearchParams()
  const token = searchParams.get('token') ?? ''
  const [password, setPassword] = useState('')
  const [repeated, setRepeated] = useState('')

  const reset = useMutation<unknown, ApiError, void>({
    mutationFn: () => authApi.resetPassword({ token, newPassword: password }),
  })

  const mismatch = repeated.length > 0 && password !== repeated

  if (!token) {
    return (
      <div className="mx-auto max-w-md px-4 py-16 sm:px-6">
        <Card className="text-center">
          <h2 className="mb-2 text-xl font-bold text-danger">Link nije ispravan</h2>
          <p className="text-sm text-ink-soft">
            Zatrazite novi link na stranici{' '}
            <Link to="/zaboravljena-lozinka" className="text-purple hover:underline">
              Zaboravljena lozinka
            </Link>
            .
          </p>
        </Card>
      </div>
    )
  }

  return (
    <div className="mx-auto max-w-md px-4 py-16 sm:px-6">
      <Card>
        <h2 className="mb-4 text-xl font-bold text-ink">Nova lozinka</h2>

        {reset.isSuccess ? (
          <>
            <p className="mb-4 text-sm text-ink-soft">Lozinka je promenjena. Sada se mozete prijaviti.</p>
            <Link to="/prijava">
              <Button>Prijavi se</Button>
            </Link>
          </>
        ) : (
          <form
            className="flex flex-col gap-4"
            onSubmit={(e) => {
              e.preventDefault()
              if (!mismatch) reset.mutate()
            }}
          >
            <Input
              label="Nova lozinka"
              type="password"
              minLength={8}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
            <Input
              label="Ponovite lozinku"
              type="password"
              value={repeated}
              onChange={(e) => setRepeated(e.target.value)}
              error={mismatch ? 'Lozinke se ne poklapaju.' : undefined}
              required
            />
            {reset.isError && (
              <p className="text-sm text-danger">{reset.error.detail ?? 'Link je istekao ili nije ispravan.'}</p>
            )}
            <Button type="submit" isLoading={reset.isPending} disabled={mismatch}>
              Sacuvaj lozinku
            </Button>
          </form>
        )}
      </Card>
    </div>
  )
}
