import { useState } from 'react'
import { useBrief, useShopSettings } from '../api/hooks'
import type { BriefPeriod } from '../api/types'
import { Brief } from '../components/Brief'
import { Segmented } from '../components/forms'
import { ResellFrame } from '../components/Resell'
import { Loaded } from '../components/ui'
import { useI18n } from '../i18n'

/** The money brief of today (docs/PLAN_0.9.md, section 8): the day or the last 7 days, as chosen in Settings, Alerts. */
export function BriefPage() {
  const { t } = useI18n()
  const settings = useShopSettings().data
  const [chosen, setChosen] = useState<BriefPeriod | null>(null)
  const period = chosen ?? (settings?.brief === 'week' ? 'week' : 'day')
  const brief = useBrief(period)
  return (
    <ResellFrame lead={t('brief.lead')}>
      <Segmented<BriefPeriod>
        label={t('brief.period')}
        value={period}
        onChange={setChosen}
        options={[
          { value: 'day', label: t('brief.day') },
          { value: 'week', label: t('brief.week') },
        ]}
      />
      <Loaded query={brief} rows={4}>
        {(data) => <Brief brief={data} />}
      </Loaded>
    </ResellFrame>
  )
}
