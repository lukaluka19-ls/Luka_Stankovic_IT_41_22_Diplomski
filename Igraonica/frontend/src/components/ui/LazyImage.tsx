import { type ImgHTMLAttributes, useState } from 'react'
import clsx from 'clsx'

// Slika se preuzima tek kada se priblizi vidljivom delu stranice, a do tada
// stoji blagi obris koji pulsira. Po ucitavanju se slika postepeno pojavljuje.
export function LazyImage({ className, onLoad, ...props }: ImgHTMLAttributes<HTMLImageElement>) {
  const [loaded, setLoaded] = useState(false)

  return (
    <div className={clsx('relative overflow-hidden', !loaded && 'min-h-40 animate-pulse bg-purple-light/50')}>
      <img
        loading="lazy"
        decoding="async"
        onLoad={(e) => {
          setLoaded(true)
          onLoad?.(e)
        }}
        className={clsx('transition-opacity duration-500 ease-out', loaded ? 'opacity-100' : 'opacity-0', className)}
        {...props}
      />
    </div>
  )
}
