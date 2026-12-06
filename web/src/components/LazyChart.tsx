import { lazy, Suspense, type ComponentProps } from 'react'

// The chart library is the largest part of the app and only three screens need it.
const TimeChart = lazy(() => import('./charts'))
const ShopHistory = lazy(() => import('./ShopHistory'))

const fallback = <div className="h-64 animate-pulse rounded-xl bg-well" />

export function LazyChart(props: ComponentProps<typeof TimeChart>) {
  return (
    <Suspense fallback={fallback}>
      <TimeChart {...props} />
    </Suspense>
  )
}

export function LazyShopHistory(props: ComponentProps<typeof ShopHistory>) {
  return (
    <Suspense fallback={fallback}>
      <ShopHistory {...props} />
    </Suspense>
  )
}
