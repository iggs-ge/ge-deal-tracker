import { lazy, Suspense, type ComponentProps } from 'react'

// The chart library is the largest part of the app and only a few screens need it.
const TimeChart = lazy(() => import('./charts'))
const ShopHistory = lazy(() => import('./ShopHistory'))
const PriceChart = lazy(() => import('./PriceChart'))
const MiniPriceChart = lazy(() => import('./PriceChart').then((x) => ({ default: x.MiniPriceChart })))
const IndexChart = lazy(() => import('./IndexChart'))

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

export function LazyPriceChart(props: ComponentProps<typeof PriceChart>) {
  return (
    <Suspense fallback={fallback}>
      <PriceChart {...props} />
    </Suspense>
  )
}

export function LazyMiniPriceChart(props: ComponentProps<typeof MiniPriceChart>) {
  return (
    <Suspense fallback={<div className="h-28 animate-pulse rounded-xl bg-well" />}>
      <MiniPriceChart {...props} />
    </Suspense>
  )
}

export function LazyIndexChart(props: ComponentProps<typeof IndexChart>) {
  return (
    <Suspense fallback={fallback}>
      <IndexChart {...props} />
    </Suspense>
  )
}
