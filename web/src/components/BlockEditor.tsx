import { useRef, useState } from 'react'
import { useSaveShopSettings, useShops } from '../api/hooks'
import type { ShopBlock, ShopSettings } from '../api/types'
import { useI18n, type Key } from '../i18n'
import { moved, newYearKey } from '../lib/shops'
import { RemoveButton, SelectField, Switch } from './forms'
import { KindsPicker } from './ShopKinds'
import { ActionError, Button, Card } from './ui'

const BLOCKS: Record<string, Key> = {
  glance: 'home.glance', brief: 'home.look', myList: 'nav.myList', newYear: 'newYear.title', ideas: 'home.ideas', worthALook: 'home.worthALook', endsSoon: 'home.endsSoon', secondHand: 'home.secondHand', toSell: 'home.toSell', cheaper: 'home.cheaper', dataToday: 'home.dataToday',
}
/** As on the server, ShopSettings.AllBlocks. */
const HIDDEN_AT_FIRST = ['toSell', 'cheaper', 'dataToday']
const AT_FIRST: ShopBlock[] = Object.keys(BLOCKS).map((code) => ({ code, shown: !HIDDEN_AT_FIRST.includes(code), rows: 3, value: null }))
/** Home shows 3 rows of a block at first, at most 5 (docs/PLAN_0.12.md, section 5.2); 10 of an older choice is shown as 5. */
const ROWS = [3, 5]
const WITHOUT_ROWS = ['newYear', 'glance', 'brief']
const keyOf = (x: ShopBlock) => `${x.code} ${x.value ?? ''}`

/** The parts of the home page. Saved at once. The button that was pressed keeps the focus, so "Up" can be pressed again. */
export function BlockEditor({ settings }: { settings: ShopSettings }) {
  const { t } = useI18n()
  const kinds = useShops().data?.kinds ?? []
  const list = useRef<HTMLUListElement>(null)
  const [blocks, setBlocks] = useState(settings.blocks)
  const save = useSaveShopSettings()
  const nameOf = (x: ShopBlock) => (x.code === 'search' ? x.value! : x.code === 'kind' ? (kinds.find((k) => k.code === x.value)?.name ?? x.value!) : t(x.code === 'newYear' ? newYearKey() : BLOCKS[x.code]))
  const shown = blocks.filter((x) => BLOCKS[x.code] || x.value)
  const searches = settings.savedSearches.filter((x) => !shown.some((b) => b.code === 'search' && b.value === x.name))

  function change(next: ShopBlock[], focus?: { key: string; step: 'up' | 'down' }) {
    setBlocks(next)
    save.mutate(() => ({ blocks: next }), { onError: () => setBlocks(settings.blocks) })
    if (!focus) return
    requestAnimationFrame(() => {
      const row = list.current?.querySelector(`[data-block="${CSS.escape(focus.key)}"]`)
      const button = row?.querySelector<HTMLButtonElement>(`[data-move="${focus.step}"]`)
      // At the end of the list this button is off. Then the other one goes on.
      ;(button?.disabled ? row?.querySelector<HTMLButtonElement>('[data-move]:not(:disabled)') : button)?.focus()
    })
  }
  const add = (code: 'search' | 'kind', value: string) => change([{ code, value, shown: true, rows: 5 }, ...shown])

  return (
    <Card className="max-w-2xl p-4 sm:p-5">
      <ul ref={list} className="divide-y divide-line">
        {shown.map((block, i) => {
          const name = nameOf(block)
          const replace = (part: Partial<ShopBlock>) => change(shown.map((x) => (x === block ? { ...x, ...part } : x)))
          return (
            <li key={keyOf(block)} data-block={keyOf(block)} className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 py-2">
              <Switch showLabel checked={block.shown} onChange={(on) => replace({ shown: on })} label={name} />
              <span className="ml-auto flex flex-wrap items-center justify-end gap-1">
                {block.value !== null && <RemoveButton label={t('form.removeValue', { value: name })} onClick={() => change(shown.filter((x) => x !== block))} />}
                {block.shown && !WITHOUT_ROWS.includes(block.code) && (
                  <span className="w-24">
                    <SelectField hideLabel label={t('home.rowsLabel', { name })} value={String(Math.min(block.rows, 5))} onChange={(rows) => replace({ rows: Number(rows) })} options={ROWS.map((n) => ({ value: String(n), label: t('home.rows', { n }) }))} />
                  </span>
                )}
                {(['up', 'down'] as const).map((step) => (
                  <Button
                    key={step}
                    data-move={step}
                    aria-label={t(`home.${step}Label`, { name })}
                    disabled={step === 'up' ? i === 0 : i === shown.length - 1}
                    onClick={() => change(moved(shown, i, step === 'up' ? -1 : 1), { key: keyOf(block), step })}
                  >
                    {t(`home.${step}`)}
                  </Button>
                ))}
              </span>
            </li>
          )
        })}
      </ul>
      <div className="mt-4 grid gap-4 border-t border-line pt-4 sm:grid-cols-2">
        <KindsPicker single label={t('home.addKind')} values={[]} onChange={([kind]) => kind && !shown.some((x) => x.code === 'kind' && x.value === kind) && add('kind', kind)} />
        {searches.length > 0 ? (
          <SelectField label={t('home.addSearch')} value="" onChange={(name) => name && add('search', name)} options={[{ value: '', label: t('home.chooseSearch') }, ...searches.map((x) => ({ value: x.name, label: x.name }))]} />
        ) : (
          settings.savedSearches.length === 0 && <p className="text-sm text-muted sm:pt-6">{t('home.noSearches')}</p>
        )}
      </div>
      <div className="mt-3 flex flex-wrap items-center gap-3">
        <Button kind="plain" className="-ml-2" onClick={() => change(AT_FIRST)}>
          {t('home.asAtFirst')}
        </Button>
        <span role="status" className="text-sm text-muted">
          {save.isSuccess && t('common.saved')}
        </span>
        <ActionError error={save.error} />
      </div>
    </Card>
  )
}
