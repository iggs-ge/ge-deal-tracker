import { useState } from 'react'
import { useSaveShopSettings, useShopPrices, useShops, useShopSettings, useShopSuggest } from '../api/hooks'
import type { ShopAudience, ShopSettings, ShopSizeType } from '../api/types'
import { BlockEditor } from '../components/BlockEditor'
import { Checkbox, MultiPicker } from '../components/forms'
import { KindsPicker } from '../components/ShopKinds'
import { useToast } from '../components/toast'
import { ActionError, BackLink, Button, Card, Loaded, Page, Section } from '../components/ui'
import { useI18n } from '../i18n'
import { HIDDEN_WORDS } from '../lib/shops'

const GROUPS = ['women', 'men', 'children'] as const
const TYPES: ShopSizeType[] = ['clothes', 'shoes']
const MAX_WORD = 40
const MAX_SIZE = 30
const QUICK_SIZES = 8
/** "S, M" typed at once are two. */
const split = (typed: string[], max: number) => [...new Set(typed.flatMap((x) => x.split(/[,;]/)).map((x) => x.trim().slice(0, max)).filter(Boolean))]

/** What Home, New Year and the offers show. Nothing has to be filled in: empty means everything. */
export function WantToSeePage() {
  const { t } = useI18n()
  const settings = useShopSettings()
  return (
    <>
      <BackLink to="/settings">{t('nav.settings')}</BackLink>
      <Page title={t('want.title')} lead={t('want.lead')}>
        <Loaded query={settings}>
          {(data) => (
            <div className="space-y-8">
              <Form settings={data} />
              <Section title={t('want.home')} hint={t('want.homeHint')}>
                <BlockEditor settings={data} />
              </Section>
            </div>
          )}
        </Loaded>
      </Page>
    </>
  )
}

type Choice = Pick<ShopSettings, 'kinds' | 'shops' | 'hiddenWords' | 'audiences' | 'sizes'>

/** Each change is saved at once and can be undone, so there is no draft to lose. */
function Form({ settings }: { settings: ShopSettings }) {
  const { t, f } = useI18n()
  const toast = useToast()
  const shops = useShops().data
  // What was chosen, until the server has answered. The order of the home page is saved by itself.
  const [now, setNow] = useState<Choice>({ kinds: settings.kinds, shops: settings.shops, hiddenWords: settings.hiddenWords, audiences: settings.audiences, sizes: settings.sizes })
  const save = useSaveShopSettings()

  function store(next: Choice, before: Choice, isUndo = false) {
    setNow(next)
    // At least one. Until then the last choice counts, and the form says so.
    if (next.audiences.length === 0) return
    const valid = before.audiences.length > 0 ? before : { ...before, audiences: settings.audiences }
    save.mutate(() => next, {
      onSuccess: () => toast({ text: t(isUndo ? 'want.undone' : 'common.saved'), actions: isUndo ? [] : [{ label: t('common.undo'), run: () => store(valid, next, true) }] }),
      onError: () => setNow(valid),
    })
  }
  const set = (change: Partial<Choice>) => store({ ...now, ...change }, now)
  const sizesOf = (audience: ShopAudience, type: ShopSizeType) => now.sizes.find((x) => x.audience === audience && x.type === type)?.names ?? []
  const setSizes = (audience: ShopAudience, type: ShopSizeType, typed: string[]) => {
    const names = split(typed, MAX_SIZE)
    set({ sizes: [...now.sizes.filter((x) => x.audience !== audience || x.type !== type), ...(names.length > 0 ? [{ audience, type, names }] : [])] })
  }
  const setWords = (words: string[]) => set({ hiddenWords: split(words, MAX_WORD).filter((w) => w.length > 1) })

  return (
    <Card className="space-y-7 p-5 sm:p-7">
      <div className="grid gap-x-8 gap-y-5 md:grid-cols-2">
        <KindsPicker label={t('want.kinds')} hint={t('want.kindsHint')} values={now.kinds} onChange={(kinds) => set({ kinds })} />
        <MultiPicker
          label={t('want.shops')}
          hint={t('want.shopsHint')}
          values={now.shops}
          onChange={(codes) => set({ shops: codes })}
          options={(shops?.shops ?? []).map((s) => ({ value: s.code, label: s.name, note: s.priceCount > 0 ? f.num(s.priceCount) : undefined }))}
          onlyKnown={{ note: t('want.unknownShop') }}
          all
        />
      </div>
      <div className="max-w-xl space-y-3">
        <MultiPicker
          label={t('want.words')}
          hint={t('want.wordsHint')}
          values={now.hiddenWords}
          onChange={setWords}
          options={Object.values(HIDDEN_WORDS).flatMap((words) => Object.entries(words).map(([value, label]) => ({ value, label: t(label) })))}
          examples
          all
        />
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-sm text-muted">{t('want.wordGroups')}</span>
          {(Object.keys(HIDDEN_WORDS) as (keyof typeof HIDDEN_WORDS)[]).map((group) => {
            const words = Object.keys(HIDDEN_WORDS[group])
            const on = words.every((w) => now.hiddenWords.includes(w))
            return (
              <Button key={group} aria-pressed={on} className={on ? 'bg-ink! text-canvas!' : ''} onClick={() => setWords(on ? now.hiddenWords.filter((w) => !words.includes(w)) : [...now.hiddenWords, ...words])}>
                {t(`hide.${group}`)}
              </Button>
            )
          })}
        </div>
        {now.hiddenWords.length > 0 && (
          <ul aria-label={t('want.hides')} className="space-y-0.5 text-sm text-muted">
            {now.hiddenWords.map((word) => (
              <HiddenCount key={word} word={word} />
            ))}
          </ul>
        )}
      </div>
      <fieldset>
        <legend className="font-semibold">{t('want.audiences')}</legend>
        <div className="mt-2 flex flex-wrap gap-x-6">
          {GROUPS.map((x) => (
            <Checkbox key={x} checked={now.audiences.includes(x)} onChange={(on) => set({ audiences: GROUPS.filter((g) => (g === x ? on : now.audiences.includes(g))) })}>
              {t(`whom.${x}`)}
            </Checkbox>
          ))}
        </div>
        {now.audiences.length === 0 && (
          <p role="alert" className="mt-1 text-sm text-bad">
            {t('want.noAudience')}
          </p>
        )}
      </fieldset>
      <fieldset>
        <legend className="font-semibold">{t('want.sizes')}</legend>
        <p className="mt-1 max-w-[70ch] text-sm text-muted">{t('want.sizesHint')}</p>
        <div className="mt-4 space-y-5">
          {GROUPS.filter((x) => now.audiences.includes(x)).map((x) => (
            <div key={x} className="grid gap-x-8 gap-y-5 sm:grid-cols-2">
              {TYPES.map((type) => (
                <Sizes key={type} type={type} whom={x} label={t(`want.sizes.${type}`, { whom: t(`whom.${x}`) })} values={sizesOf(x, type)} onChange={(names) => setSizes(x, type, names)} />
              ))}
            </div>
          ))}
        </div>
      </fieldset>
      <ActionError error={save.error} />
    </Card>
  )
}

/** As the shops write them, with the number of prices. The most frequent ones need one click. */
function Sizes({ type, whom, label, values, onChange }: { type: ShopSizeType; whom: string; label: string; values: string[]; onChange: (names: string[]) => void }) {
  const { t, f } = useI18n()
  // Children have their own sizes. Shoes of size 40 are no help there.
  const sizes = useShopSuggest('', 'size', { kind: type, whom }).data?.sizes ?? []
  const quick = sizes.toSorted((a, b) => b.count - a.count).slice(0, QUICK_SIZES).filter((x) => !values.includes(x.value))
  return (
    <div className="space-y-2">
      <MultiPicker label={label} values={values} onChange={onChange} options={sizes.map((x) => ({ value: x.value, label: x.name, note: f.num(x.count) }))} examples all />
      {quick.length > 0 && (
        <div className="flex flex-wrap gap-1.5">
          {quick.map((x) => (
            <button key={x.value} type="button" aria-label={t('want.addSize', { size: x.name, whom: label })} onClick={() => onChange([...values, x.value])} className="min-h-9 rounded-lg bg-press px-2.5 text-sm hover:bg-press-more">
              {x.name} <span className="text-ink/75">{f.num(x.count)}</span>
            </button>
          ))}
        </div>
      )}
    </div>
  )
}

/** The search finds a little more than the filter hides, so it is "about". */
function HiddenCount({ word }: { word: string }) {
  const { t, f } = useI18n()
  const found = useShopPrices({ q: word, mine: false, page: 1 }).data
  const known = Object.values(HIDDEN_WORDS).flatMap((x) => Object.entries(x)).find(([value]) => value === word)
  return found ? <li>{t('want.hidesCount', { word: known ? t(known[1]) : word, n: found.total, count: f.num(found.total) })}</li> : null
}
