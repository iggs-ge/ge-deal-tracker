import type { FlipInputDto } from '../api/types'
import { today } from './format'

export interface CostDraft {
  name: string
  amountGel: number | null
}

/** A purchase or plan being written. Apart from FlipDialog, so a page can make one without loading the dialog. */
export interface Draft extends Omit<FlipInputDto, 'buyPriceGel' | 'actualCosts' | 'sellingFeePct'> {
  /** For all pieces. */
  buyPriceGel: number | null
  /** Null: those that are saved for the category, until the customer changes a line. */
  actualCosts: CostDraft[] | null
  /** Null: the saved one. */
  sellingFeePct: number | null
}

export const emptyFlip = (category: string): Draft => ({
  listingId: null,
  title: '',
  category,
  buyPriceGel: null,
  boughtAt: today(),
  boughtWhere: null,
  actualCosts: null,
  sellPriceGel: null,
  soldAt: null,
  soldWhere: null,
  notes: null,
  shopProductId: null,
  planned: false,
  hopedPriceGel: null,
  sellBy: null,
  sellingFeePct: null,
})
