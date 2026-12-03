import { lazy, Suspense, type ComponentProps } from 'react'

// The chart library is the largest part of the app and only two screens need it.
const TimeChart = lazy(() => import('./charts'))

export function LazyChart(props: ComponentProps<typeof TimeChart>) {
  return (
    <Suspense fallback={<div className="h-64 animate-pulse rounded-xl bg-well" />}>
      <TimeChart {...props} />
    </Suspense>
  )
}
