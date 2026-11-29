export function statusTone(status: string): 'success' | 'warning' | 'danger' | 'neutral' {
  switch (status) {
    case 'Confirmed':
    case 'Completed':
      return 'success'
    case 'PendingConfirmation':
      return 'warning'
    case 'CancelledByClient':
    case 'CancelledByAdmin':
    case 'AutoExpired':
      return 'danger'
    default:
      return 'neutral'
  }
}
