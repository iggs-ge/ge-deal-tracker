import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import type { ReactNode } from 'react'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router'
import { afterEach, describe, expect, test, vi } from 'vitest'
import type { ShopPointDto, ShopTargetDto } from '../src/api/types'
import { ChartCard } from '../src/components/ChartCard'
import { CompareTracked } from '../src/components/CompareTracked'
import { Age, Change } from '../src/components/domain'
import { StepLine } from '../src/components/StepLine'
import { FilterRow, StatTile, TabBar, TooEarly } from '../src/components/ui'
import { seriesColour } from '../src/lib/colours'
import { periodsOfPoints } from '../src/lib/history'
import { reloadOnce } from '../src/lib/reload'

/** The design system in code (docs/PLAN_0.12.md, section 4; DESIGN.md). */

afterEach(() => {
  vi.useRealTimers()
})

/** Today in Tbilisi is 8 Dec 2026, 14:00. */
const at8Dec = () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-08T10:00:00Z'))
}

function Address() {
  const { pathname, search } = useLocation()
  return <output aria-label="Address">{`${pathname}${search}`}</output>
}

const address = () => screen.getByRole('status', { name: 'Address' }).textContent
const point = (day: string, price: number, afterGap = false): ShopPointDto => ({ day, price, afterGap })

const inRouter = (ui: ReactNode, path = '/') =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <Routes>
        <Route
          path="*"
          element={
            <>
              {ui}
              <Address />
            </>
          }
        />
      </Routes>
    </MemoryRouter>,
  )

describe('tokens', () => {
  const files = (dir: string): string[] => readdirSync(dir).flatMap((name) => (statSync(join(dir, name)).isDirectory() ? files(join(dir, name)) : [join(dir, name)]))

  test('no arbitrary text size or radius is left in src: every one is a named token', () => {
    const found = files('src')
      .filter((x) => /\.(tsx?|css)$/.test(x))
      .flatMap((file) => [...readFileSync(file, 'utf8').matchAll(/\b(text|rounded)-\[[^\]]*\]/g)].map((m) => `${file}: ${m[0]}`))
    expect(found).toEqual([])
  })

  test('the named sizes, the tab radius and the chart colours of DESIGN.md are in the theme', () => {
    const css = readFileSync('src/index.css', 'utf8')
    for (const [name, value] of [
      ['--text-figure', '2.5rem'], ['--text-title', '1.75rem'], ['--text-title-lg', '2.125rem'], ['--text-stat', '1.5rem'], ['--text-body', '15px'], ['--text-caption', '13px'],
      ['--text-tab', '11px'], ['--text-tab-narrow', '10px'], ['--radius-tab', '10px'],
      ['--color-down', 'light-dark(#0071e3, #2997ff)'], ['--color-up', 'light-dark(#c2570c, #e07a2f)'], ['--color-flat', 'light-dark(#c7c7cc, #48484a)'],
      ['--color-heat1', 'light-dark(#84b9f3, #1757ac)'], ['--color-heat5', 'light-dark(#0e3d7e, #b6d5f8)'],
      ['--color-on-heat3', 'light-dark(#1d1d1f, #1c1c1e)'], ['--color-on-heat5', 'light-dark(#ffffff, #1c1c1e)'],
    ])
      expect(css).toContain(`${name}: ${value};`)
  })
})

const tracked = (id: number, name: string) =>
  ({ id, name, now: null, lowest: null, highest: null, startPrice: null, points: [point('2026-12-01', 100 + id), point('2026-12-05', 90 + id)] }) as unknown as ShopTargetDto
/** The colour of each line in the legend of a chart, by its name. */
const colours = async () =>
  Object.fromEntries(
    within(await screen.findByRole('list', { name: 'Legend' }))
      .getAllByRole('listitem')
      .map((x) => [x.textContent, x.querySelector('span')!.style.background]),
  )

describe('seriesColour', () => {
  test('a shop keeps its colour when another one is hidden', () => {
    const keys = ['A', 'B', 'C']
    const all = keys.map((x) => seriesColour(x, keys))
    expect(all).toEqual(['var(--color-series)', 'var(--color-series2)', 'var(--color-series3)'])
    const shown = keys.filter((x) => x !== 'B')
    expect(shown.map((x) => seriesColour(x, keys))).toEqual([all[0], all[2]])
  })

  test('in Compare, a product keeps its colour when another one is removed, and a new one takes the free colour', async () => {
    vi.stubGlobal('fetch', async () => new Response(null, { status: 404 }))
    const targets = [tracked(1, 'Alpha'), tracked(2, 'Beta'), tracked(3, 'Gamma')]
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    render(
      <QueryClientProvider client={client}>
        <CompareTracked targets={targets} name={(x) => x.name} />
      </QueryClientProvider>,
    )
    const user = userEvent.setup()
    await user.click(screen.getByRole('combobox', { name: 'Product' }))
    await user.click(await screen.findByRole('option', { name: /Gamma/ }))
    expect(await colours()).toEqual({ Alpha: 'var(--color-series)', Beta: 'var(--color-series2)', Gamma: 'var(--color-series3)' })

    await user.click(screen.getByRole('button', { name: 'Remove Alpha' }))
    expect(await colours()).toEqual({ Beta: 'var(--color-series2)', Gamma: 'var(--color-series3)' })

    await user.click(screen.getByRole('combobox', { name: 'Product' }))
    await user.click(await screen.findByRole('option', { name: /Alpha/ }))
    expect(await colours()).toEqual({ Alpha: 'var(--color-series)', Beta: 'var(--color-series2)', Gamma: 'var(--color-series3)' })
  })

  test('there are five colours and no sixth is made up: the rest are grey', () => {
    const keys = [1, 2, 3, 4, 5, 6]
    expect(seriesColour(5, keys)).toBe('var(--color-series5)')
    expect(seriesColour(6, keys)).toBe('var(--color-edge)')
  })
})

describe('the sparkline keeps gaps', () => {
  test('a point after a gap begins a new line, so no line is drawn over the days nobody looked', () => {
    const { container } = render(<StepLine points={[point('2026-12-01', 100), point('2026-12-05', 100), point('2026-12-20', 90, true)]} />)
    const d = container.querySelector('path')!.getAttribute('d')!
    expect(d.match(/M/g)).toHaveLength(2)
    // The first line ends on 5 Dec: the next command after it moves, it does not draw.
    expect(d.split('M')[1]).toMatch(/H[\d.]+V[\d.]+$/)
  })

  test('a price seen on one day between gaps is still drawn: a dot, never a move alone', () => {
    // The points of TrackHistoryTests: each of the three prices stands alone between gaps.
    const { container } = render(<StepLine points={[point('2026-12-01', 100), point('2026-12-06', 80, true), point('2026-12-10', 70, true)]} />)
    const [line, dots] = [...container.querySelectorAll('path')].map((x) => x.getAttribute('d')!)
    const starts = line.split('M').slice(1)
    expect(starts).toHaveLength(3)
    // A move alone paints nothing: each price but the last (it has the end dot) gets a line of no length, which round caps paint as a dot.
    expect(dots).toBe(starts.slice(0, -1).map((x) => `M${x}h0`).join(''))
    expect(container.querySelector('span.bg-series')).toBeTruthy()
  })

  test('a line of two days or more gets no dot', () => {
    const { container } = render(<StepLine points={[point('2026-12-01', 100), point('2026-12-05', 90), point('2026-12-20', 90, true)]} />)
    expect(container.querySelectorAll('path')).toHaveLength(1)
  })

  test('without gaps it is one line', () => {
    const { container } = render(<StepLine points={[point('2026-12-01', 100), point('2026-12-03', 90), point('2026-12-05', 90)]} />)
    expect(container.querySelector('path')!.getAttribute('d')!.match(/M/g)).toHaveLength(1)
  })

  test('periods made of points end before a gap instead of running over it', () => {
    const periods = periodsOfPoints([point('2026-12-01', 100), point('2026-12-05', 100), point('2026-12-20', 90, true), point('2026-12-22', 90)])
    // The last day before a gap and the last day of all are points of their own, but not periods of their own when the price is the same.
    expect(periods.map((p) => [p.firstDay, p.lastDay, p.price])).toEqual([
      ['2026-12-01', '2026-12-05', 100],
      ['2026-12-20', '2026-12-22', 90],
    ])
  })

  test('a change of price, or the same price after a gap, is a period of its own', () => {
    const periods = periodsOfPoints([point('2026-12-01', 100), point('2026-12-03', 90), point('2026-12-06', 90, true), point('2026-12-07', 80)])
    expect(periods.map((p) => [p.firstDay, p.lastDay, p.price])).toEqual([
      ['2026-12-01', '2026-12-02', 100],
      ['2026-12-03', '2026-12-03', 90],
      ['2026-12-06', '2026-12-06', 90],
      ['2026-12-07', '2026-12-07', 80],
    ])
  })
})

describe('Change', () => {
  test('a drop: arrow, amount, signed percent, and words for a screen reader', () => {
    render(<Change gel={-12} pct={-8} />)
    expect(screen.getByText('12 ₾ (−8%)')).toBeTruthy()
    expect(screen.getByText('▼')).toBeTruthy()
    expect(screen.getByText('down 12 lari, 8 percent')).toBeTruthy()
  })

  test('a rise, its base, and one decimal only under 1%', () => {
    render(<Change gel={3.9} pct={0.42} since="since 1 Dec" />)
    expect(screen.getByText('3.90 ₾ (+0.4%) since 1 Dec')).toBeTruthy()
    expect(screen.getByText('▲')).toBeTruthy()
    expect(screen.getByText('up 3.90 lari, 0.4 percent, since 1 Dec')).toBeTruthy()
  })

  test('whole percents from 1% up; no change says so', () => {
    const { unmount } = render(<Change gel={-150} pct={-12.6} />)
    expect(screen.getByText('150 ₾ (−13%)')).toBeTruthy()
    unmount()
    render(<Change gel={0} pct={0} />)
    expect(screen.getByText('No change')).toBeTruthy()
    expect(screen.queryByText('▼')).toBeNull()
    expect(screen.queryByText('▲')).toBeNull()
  })

  test('the arrow wears the direction colour, the numbers stay ink', () => {
    render(<Change gel={-12} pct={-8} />)
    expect(screen.getByText('▼').className).toContain('text-down')
    expect(screen.getByText('12 ₾ (−8%)').className).not.toMatch(/text-(down|up)/)
  })
})

describe('Age', () => {
  test('the words of each age', () => {
    at8Dec()
    const { rerender } = render(<Age day="2026-12-08" at="2026-12-07T21:12:00Z" />)
    expect(screen.getByText('seen today at 01:12')).toBeTruthy()
    rerender(<Age day="2026-12-07" />)
    expect(screen.getByText('seen yesterday')).toBeTruthy()
    rerender(<Age day="2026-12-03" />)
    expect(screen.getByText('seen 5 days ago')).toBeTruthy()
    rerender(<Age day="2026-12-08" on />)
    expect(screen.getByText('seen on 8 Dec')).toBeTruthy()
  })

  test('older than 7 days: muted, and with oldNote it says that it counts for nothing', () => {
    at8Dec()
    const { container, rerender } = render(<Age day="2026-11-30" oldNote />)
    expect(screen.getByText('seen 8 days ago')).toBeTruthy()
    expect(screen.getByText('old price, counts for nothing')).toBeTruthy()
    rerender(<Age day="2026-12-01" oldNote />)
    expect(screen.queryByText('old price, counts for nothing')).toBeNull()
    expect(container.firstElementChild!.className).toContain('text-muted')
  })
})

describe('TooEarly', () => {
  test('names its day', () => {
    render(<TooEarly day="2027-01-03" />)
    expect(screen.getByText('Too early to say: from 3 Jan.')).toBeTruthy()
  })
})

describe('StatTile', () => {
  test('label, value, change and age; as a link its name reads label, value and change', () => {
    at8Dec()
    inRouter(<StatTile label="Price changes found since yesterday" value="38" change={<Change gel={-12} pct={-8} />} age="as of today 06:00" to="/dashboards/changes?days=1" />)
    const link = screen.getByRole('link')
    expect(link.getAttribute('href')).toBe('/dashboards/changes?days=1')
    expect(link.textContent).toContain('Price changes found since yesterday')
    expect(screen.getByText('as of today 06:00')).toBeTruthy()
    expect(screen.getByRole('link', { name: /^Price changes found since yesterday 38 .*down 12 lari, 8 percent/ })).toBe(link)
  })

  test('without a link it is a plain tile, and the label has no colon', () => {
    render(<StatTile label="Tied up" value="179 ₾" />)
    expect(screen.queryByRole('link')).toBeNull()
    expect(screen.getByText('Tied up').textContent).not.toContain(':')
    expect(screen.getByText('179 ₾').className).toContain('text-stat')
  })
})

describe('TabBar', () => {
  const six = ['Prices', 'Changes', 'Kinds', 'Money', 'Data', 'USA'].map((label) => ({ to: `/d/${label.toLowerCase()}`, label }))
  const eight = ['Budget', 'Ideas', 'Purchases', 'Niches', 'From the USA', 'When to buy', 'Costs', 'Brief'].map((label) => ({ to: `/r/${label.toLowerCase().replaceAll(' ', '-')}`, label }))

  test('up to 6 tabs all show, with no More; the open one is current and in weight 600', () => {
    inRouter(<TabBar label="Dashboards" tabs={six} current="/d/kinds" />)
    const nav = screen.getByRole('navigation', { name: 'Dashboards' })
    expect(within(nav).getAllByRole('link')).toHaveLength(6)
    expect(within(nav).queryByRole('button')).toBeNull()
    const current = within(nav).getByRole('link', { name: 'Kinds' })
    expect(current.getAttribute('aria-current')).toBe('page')
    expect(current.className).toContain('font-semibold')
    expect(within(nav).getByRole('link', { name: 'Prices' }).className).toContain('font-medium')
    expect(nav.className).toContain('flex-wrap')
  })

  test('from 7 tabs: the first 4 show and the rest are under More, which says where you are', async () => {
    const user = userEvent.setup()
    inRouter(<TabBar label="Buy to resell" tabs={eight} current="/r/costs" />)
    const nav = screen.getByRole('navigation', { name: 'Buy to resell' })
    expect(within(nav).getAllByRole('link').map((x) => x.textContent)).toEqual(['Budget', 'Ideas', 'Purchases', 'Niches'])
    const more = within(nav).getByRole('button', { name: 'More: Costs' })
    expect(more.getAttribute('aria-expanded')).toBe('false')
    await user.click(more)
    expect(more.getAttribute('aria-expanded')).toBe('true')
    expect(within(nav).getAllByRole('link').map((x) => x.textContent)).toEqual(['Budget', 'Ideas', 'Purchases', 'Niches', 'From the USA', 'When to buy', 'Costs', 'Brief'])
    expect(within(nav).getByRole('link', { name: 'Costs' }).getAttribute('aria-current')).toBe('page')
    await user.keyboard('{Escape}')
    expect(more.getAttribute('aria-expanded')).toBe('false')
    expect(within(nav).getAllByRole('link')).toHaveLength(4)
    expect(document.activeElement).toBe(more)
  })

  test('More reads "More" while the open page is one of the first four, and a link under it goes there and closes it', async () => {
    const user = userEvent.setup()
    inRouter(<TabBar label="Buy to resell" tabs={eight} current="/r/budget" />, '/r/budget')
    const more = screen.getByRole('button', { name: 'More' })
    await user.click(more)
    await user.click(screen.getByRole('link', { name: 'When to buy' }))
    expect(address()).toBe('/r/when-to-buy')
    expect(more.getAttribute('aria-expanded')).toBe('false')
  })

  test('More closes when the keyboard leaves it, so it does not cover the field that has the focus', async () => {
    const user = userEvent.setup()
    inRouter(
      <>
        <TabBar label="Buy to resell" tabs={eight} current="/r/budget" />
        <input aria-label="Category" />
      </>,
    )
    const more = screen.getByRole('button', { name: 'More' })
    await user.click(more)
    await user.tab() // to From the USA, inside the list
    expect(more.getAttribute('aria-expanded')).toBe('true')
    await user.tab()
    await user.tab()
    await user.tab()
    await user.tab()
    expect(document.activeElement).toBe(screen.getByRole('textbox', { name: 'Category' }))
    expect(more.getAttribute('aria-expanded')).toBe('false')
  })

  test('a click outside closes More', async () => {
    const user = userEvent.setup()
    inRouter(<TabBar label="Buy to resell" tabs={eight} current="/r/budget" />)
    await user.click(screen.getByRole('button', { name: 'More' }))
    await user.click(document.body)
    expect(screen.getByRole('button', { name: 'More' }).getAttribute('aria-expanded')).toBe('false')
  })
})

describe('FilterRow', () => {
  const filters = [
    { key: 'days', label: 'Period', options: [{ value: '1', label: '1 day' }, { value: '7', label: '7 days' }, { value: '30', label: '30 days' }], initial: '7' },
    { key: 'kind', label: 'Kind', options: [{ value: '', label: 'All kinds' }, { value: 'phones', label: 'Phones' }], initial: '', as: 'select' as const },
  ]

  test('each choice writes the address, so a view can be kept and sent; the first value is not written', async () => {
    const user = userEvent.setup()
    inRouter(<FilterRow label="Filters" filters={filters} />, '/d/changes')
    expect(screen.getByRole('radio', { name: '7 days' })).toHaveProperty('checked', true)
    await user.click(screen.getByRole('radio', { name: '30 days' }))
    expect(address()).toBe('/d/changes?days=30')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Kind' }), 'phones')
    expect(address()).toBe('/d/changes?days=30&kind=phones')
    await user.click(screen.getByRole('radio', { name: '7 days' }))
    expect(address()).toBe('/d/changes?kind=phones')
  })

  test('it reads the address it opens with', () => {
    inRouter(<FilterRow label="Filters" filters={filters} />, '/d/changes?days=1&kind=phones')
    expect(screen.getByRole('radio', { name: '1 day' })).toHaveProperty('checked', true)
    expect(screen.getByRole<HTMLSelectElement>('combobox', { name: 'Kind' }).value).toBe('phones')
    expect(screen.getByRole('group', { name: 'Filters' })).toBeTruthy()
    // The fill alone is 1.24:1 in dark mode: the chosen one is in weight 600 too, as a tab is.
    expect(screen.getByRole('radio', { name: '1 day' }).closest('label')!.className).toContain('has-checked:font-semibold')
  })
})

describe('ChartCard', () => {
  const table = { caption: 'Prices', head: ['Date', 'Price'], rows: [{ key: '1', cells: ['8 Dec', '3.90 ₾'] }] }

  test('title, what it is not, the plot, and its table under "Show as table"', () => {
    render(
      <ChartCard title="Price over time, cheapest new price per shop" note="Asking prices we saw, not sales. A gap means nobody looked." table={table}>
        <svg data-testid="plot" />
      </ChartCard>,
    )
    const card = screen.getByRole('figure', { name: 'Price over time, cheapest new price per shop' })
    expect(within(card).getByRole('heading', { name: 'Price over time, cheapest new price per shop' })).toBeTruthy()
    expect(within(card).getByText('Asking prices we saw, not sales. A gap means nobody looked.')).toBeTruthy()
    expect(within(card).getByTestId('plot')).toBeTruthy()
    expect(within(card).getByText('Show as table').tagName).toBe('SUMMARY')
    expect(within(card).getByRole('table', { name: 'Prices' })).toBeTruthy()
    expect(within(card).queryByRole('list')).toBeNull()
  })

  test('a legend from 2 series, with the colour beside the name and the name in ink', () => {
    render(
      <ChartCard title="Prices" note="Asking prices." table={table} legend={[{ key: 'a', name: 'Shop A', colour: 'var(--color-series)' }, { key: 'b', name: 'Shop B', colour: 'var(--color-series2)' }]}>
        <svg />
      </ChartCard>,
    )
    const items = within(screen.getByRole('list', { name: 'Legend' })).getAllByRole('listitem')
    expect(items.map((x) => x.textContent)).toEqual(['Shop A', 'Shop B'])
  })

  test('one series has no legend: the title names it', () => {
    render(
      <ChartCard title="Prices" note="Asking prices." table={table} legend={[{ key: 'a', name: 'Shop A', colour: 'var(--color-series)' }]}>
        <svg />
      </ChartCard>,
    )
    expect(screen.queryByRole('list', { name: 'Legend' })).toBeNull()
  })
})

describe('a page file from before an update', () => {
  test('the app loads again once, and not again within a minute, so a broken build does not reload for ever', () => {
    const store = new Map<string, string>()
    const storage = { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => void store.set(k, v) }
    const reload = vi.fn()
    expect(reloadOnce(storage, 1_000_000, reload)).toBe(true)
    expect(reloadOnce(storage, 1_030_000, reload)).toBe(false)
    expect(reload).toHaveBeenCalledTimes(1)
    expect(reloadOnce(storage, 1_061_000, reload)).toBe(true)
    expect(reload).toHaveBeenCalledTimes(2)
  })
})
