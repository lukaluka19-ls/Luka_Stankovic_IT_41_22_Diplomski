// Prikazuje se dok se kod stranice preuzima: obrisi sadrzaja umesto praznog ekrana.
export function PageLoader() {
  return (
    <div className="mx-auto max-w-6xl px-4 py-10 sm:px-6" role="status" aria-label="Ucitavanje">
      <div className="mb-4 h-9 w-64 max-w-full animate-pulse rounded-2xl bg-purple-light/70" />
      <div className="mb-8 h-4 w-96 max-w-full animate-pulse rounded-full bg-border/70" />
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {[0, 1, 2].map((i) => (
          <div key={i} className="h-40 animate-pulse rounded-3xl bg-white shadow-sm shadow-navy/5" />
        ))}
      </div>
    </div>
  )
}
