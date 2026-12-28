/**
 * Skeleton schema of the order screen: the header (its title is the order number, its actions are accept, cancel and
 * delete) over the cards of the overview tab: the order info, and beside it the linked invoice and the payer.
 *
 * The items and notes tabs are reached only once the order is read, so the overview is what a skeleton draws. The real
 * screen puts its bodies in the `card-info`, `card-invoice` and `card-payer` slots of `UiDetailCards`.
 */
import { SkeletonKind } from '@/utils/ui/skeletonSchema'
import type { DetailSkeletonSchema } from '@/utils/ui/skeletonSchema'

/** What the order screen is made of. */
const schema: DetailSkeletonSchema = {
  kind: SkeletonKind.Detail,
  header: { crumbs: true, actions: 3 },
  columns: [
    [
      {
        key: 'info',
        title: 'orders.orderDetail.orderInfo',
        rows: [
          'shared.client',
          'shared.paymentMethod',
          'shared.ipAddress',
          'orders.orderDetail.created',
          'orders.orderDetail.linesSubtotal',
        ],
      },
    ],
    [
      {
        key: 'invoice',
        title: 'orders.orderDetail.invoice',
        rows: ['shared.invoiceId', 'shared.status', 'orders.orderDetail.invoiceTotal'],
      },
      {
        key: 'payer',
        title: 'orders.orderDetail.payer',
        rows: ['shared.name', 'shared.email', 'shared.phone'],
      },
    ],
  ],
}

export default schema
