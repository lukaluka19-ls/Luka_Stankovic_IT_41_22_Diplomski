import { LoginForm } from '../features/auth/components/LoginForm'
import { ResendVerification } from '../features/auth/components/ResendVerification'
import { Card } from '../components/ui/Card'

export function LoginPage() {
  return (
    <div className="mx-auto flex max-w-md flex-col gap-6 px-4 py-16 sm:px-6">
      <LoginForm />
      <Card>
        <ResendVerification />
      </Card>
    </div>
  )
}
