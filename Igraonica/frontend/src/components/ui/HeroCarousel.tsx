import { useEffect, useReducer } from 'react'
import clsx from 'clsx'

// Fotografije za pozadinu pocetne strane.
const PHOTOS = [
  '/gallery/g06.webp',
  '/gallery/g07.jpg',
  '/gallery/g14.jpg',
  '/gallery/g10.jpg',
  '/gallery/g15.jpg',
  '/gallery/g17.jpg',
  '/gallery/g12.jpg',
  '/gallery/g19.jpg',
]

const INTERVAL_MS = 5000

interface CarouselState {
  active: number
  // fotografije koje su vec prikazane ili su sledece na redu; ostale se jos ne preuzimaju
  loaded: ReadonlySet<number>
}

function show(state: CarouselState, index: number): CarouselState {
  const next = (index + 1) % PHOTOS.length
  return { active: index, loaded: new Set([...state.loaded, index, next]) }
}

function reducer(state: CarouselState, action: { type: 'next' } | { type: 'goto'; index: number }): CarouselState {
  return action.type === 'next' ? show(state, (state.active + 1) % PHOTOS.length) : show(state, action.index)
}

export function HeroCarousel() {
  const [{ active, loaded }, dispatch] = useReducer(reducer, { active: 0, loaded: new Set([0, 1]) })

  useEffect(() => {
    const timer = setInterval(() => dispatch({ type: 'next' }), INTERVAL_MS)
    return () => clearInterval(timer)
  }, [])

  return (
    <div className="absolute inset-0 overflow-hidden">
      {PHOTOS.map((src, i) =>
        loaded.has(i) ? (
          <img
            key={src}
            src={src}
            alt=""
            decoding="async"
            fetchPriority={i === 0 ? 'high' : 'low'}
            className={clsx(
              'absolute inset-0 h-full w-full object-cover transition-opacity duration-1000 ease-in-out',
              i === active ? 'opacity-100' : 'opacity-0',
            )}
          />
        ) : null,
      )}
      {/* tamni preliv da bi tekst bio citljiv */}
      <div className="absolute inset-0 bg-gradient-to-b from-navy/85 via-navy/80 to-navy" />

      <div className="absolute bottom-5 left-1/2 flex -translate-x-1/2 gap-2">
        {PHOTOS.map((src, i) => (
          <button
            key={src}
            type="button"
            aria-label={`Prikazi fotografiju ${i + 1}`}
            onClick={() => dispatch({ type: 'goto', index: i })}
            className={clsx(
              'h-1.5 rounded-full transition-all',
              i === active ? 'w-6 bg-green' : 'w-1.5 bg-white/40 hover:bg-white/60',
            )}
          />
        ))}
      </div>
    </div>
  )
}
