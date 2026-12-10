import { useState } from 'react'
import type { ShopHistoryDto, ShopTargetDto } from '../api/types'
import { useI18n } from '../i18n'
import { Table } from './domain'
import { MultiPicker } from './forms'
import { keepPlaces } from '../lib/colours'
import { periodsOfPoints } from '../lib/history'
import { LazyShopHistory } from './LazyChart'
import { useShopWords } from './shops'
import { Card, Section } from './ui'

const MOST = 5

/** The history of some tracked products in one chart, and their numbers below. */
export function CompareTracked({ targets, name }: { targets: ShopTargetDto[]; name: (x: ShopTargetDto) => string }) {
  const { t, f } = useI18n()
  const words = useShopWords()
  const [chosen, setChosen] = useState(() => targets.slice(0, 2).map((x) => String(x.id)))
  // A product keeps its colour when another one is removed (DESIGN.md, The Fixed Order Rule).
  const [places, setPlaces] = useState<(string | null)[]>(chosen)
  const choose = (next: string[]) => {
    setChosen(next)
    setPlaces((was) => keepPlaces(was, next))
  }
  const shown = chosen.flatMap((id) => targets.find((x) => String(x.id) === id) ?? [])
  const history = shown.map((x): ShopHistoryDto => ({
    itemId: x.id, shopCode: '', shopName: name(x), place: 'online',
    periods: periodsOfPoints(x.points),
  }))
  return (
    <Section title={t('compare.title')} hint={t('compare.hint', { n: MOST })}>
      <Card className="space-y-5 p-5 sm:p-6">
        <MultiPicker
          label={t('compare.what')}
          hint={chosen.length >= MOST ? t('compare.most', { n: MOST }) : undefined}
          values={chosen}
          onChange={(next) => choose(next.slice(0, MOST))}
          options={targets.map((x) => ({ value: String(x.id), label: name(x), note: x.now ? f.price(x.now.price.price) : undefined }))}
          onlyKnown={{ note: t('compare.unknown') }}
          all
        />
        {shown.length > 1 && (
          <>
            <LazyShopHistory title={t('compare.chart')} history={history} priceFor="piece" products colourKeys={places.map((x) => (x === null ? null : Number(x)))} />
              <Table
                caption={t('compare.title')}
                head={[t('compare.what'), t('compare.now'), t('track.lowest'), t('track.highest'), t('compare.change'), t('compare.unit')]}
                rows={shown.map((x) => {
                  const now = x.now?.price ?? null
                  return {
                    key: String(x.id),
                    cells: [
                      name(x), now ? f.price(now.price) : '–', x.lowest === null ? '–' : f.price(x.lowest), x.highest === null ? '–' : f.price(x.highest), now && x.startPrice !== null ? f.signedPrice(now.price - x.startPrice) : '–',
                      now?.unitPrice != null && now.unit ? words.unitPrice(now.unitPrice, now.unit) : '–',
                    ],
                  }
                })}
              />
          </>
        )}
      </Card>
    </Section>
  )
}
