import { useState } from 'react'
import { Link } from 'react-router'
import type { ListingSummaryDto } from '../api/types'
import { useI18n } from '../i18n'
import { Table, useDomain } from './domain'
import { Button, Card, linkClass } from './ui'

const FEW = 5

/** What it was compared with, short enough to check with one look. */
export function SimilarTable({ listings }: { listings: ListingSummaryDto[] }) {
  const { t, f } = useI18n()
  const domain = useDomain()
  const [all, setAll] = useState(false)
  const area = listings.some((x) => x.areaM2 !== null)
  const price = (x: ListingSummaryDto) => (x.priceGel === null ? t('listing.noPrice') : f.gel(x.priceGel))
  const size = (x: ListingSummaryDto) => {
    if (area) return x.areaM2 === null ? '–' : f.area(x.areaM2)
    return domain.facts(x).slice(0, 2).join(', ') || '–'
  }
  return (
    <Card className="overflow-hidden">
      <Table
        caption={t('similar.title')}
        head={[t('filter.price'), ...(area ? [t('facts.perM2')] : []), t(area ? 'facts.area' : 'facts.title'), t('channels.where'), t('similar.age')]}
        rows={(all ? listings : listings.slice(0, FEW)).map((x) => ({
          key: `${x.id}-${x.url}`,
          cells: [
            <Link key="price" to={`/listings/${x.id}`} className={`font-medium ${linkClass}`}>
              {price(x)}
            </Link>,
            ...(area ? [x.pricePerM2Gel === null ? '–' : f.gel(x.pricePerM2Gel)] : []),
            size(x),
            [x.attributes.district ?? x.city].flatMap((place) => (place ? [f.place(place)] : [])).join('') || '–',
            f.relative(x.sitePostedDate ?? x.firstSeen),
          ],
        }))}
      />
      {listings.length > FEW && (
        <Button kind="plain" className="mx-2 my-1 sm:mx-3" aria-expanded={all} onClick={() => setAll(!all)}>
          {all ? t('similar.fewer') : t('similar.all', { n: listings.length })}
        </Button>
      )}
    </Card>
  )
}
