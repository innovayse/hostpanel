/**
 * What the failed accounting deliveries list is made of: a header, a search box over the plugin id and a paged table of
 * the deliveries that need a retry. `AccountingFailuresView` draws its table head from these columns and `UiSkeletonOf`
 * draws the whole list from the same data while the view's chunk is downloading.
 */
import { navTitleKey } from '@/lib/navigation'
import { AppRoute } from '@/lib/routes'
import { SkeletonKind } from '@/utils/ui/skeletonSchema'
import type { ListSkeletonSchema } from '@/utils/ui/skeletonSchema'
import { UiColumnKind, UiColumnSize } from '@/utils/ui/table'

/** The failed accounting deliveries. */
const schema: ListSkeletonSchema = {
  kind: SkeletonKind.List,
  header: { title: navTitleKey(AppRoute.BillingAccountingFailures), subtitle: 'billing.accountingFailures.subtitle' },
  toolbar: { search: true },
  table: {
    pagination: true,
    columns: [
      { key: 'when', label: 'shared.date', kind: UiColumnKind.Date },
      { key: 'plugin', label: 'billing.accountingFailures.plugin' },
      { key: 'kind', label: 'billing.accountingFailures.kind' },
      { key: 'document', label: 'billing.accountingFailures.document', kind: UiColumnKind.Id },
      { key: 'attempts', label: 'billing.accountingFailures.attempts', numeric: true, size: UiColumnSize.Compact },
      { key: 'lastError', label: 'billing.accountingFailures.lastError', size: UiColumnSize.Grow },
      { key: 'actions', actions: true },
    ],
  },
}

export default schema
