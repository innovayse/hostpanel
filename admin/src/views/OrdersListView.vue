<script setup lang="ts">
/**
 * Orders list view: a search box, a status filter and a paged table of all customer orders.
 *
 * The search text, the status filter and the page live in the address (`useListQuery`): the filter button opens the
 * status field, an applied status shows as a removable chip, and a reload or a shared link restores the same list,
 * which the API narrows before it pages. Shows order number, client, status (with the fraud score of an order held
 * for review), IP address, payment method, total, item count and date, with row actions to accept or cancel a
 * pending order and to open its detail. Reads `stores/orders`; a refused load shows `store.error` with a retry, and
 * the outcome of an accept or cancel (success, or the API's sentence) shows above the table. Cancelling is
 * confirmed first. A button in the header opens the queue of orders pending fraud review.
 */
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiEmptyState from '@/components/ui/UiEmptyState.vue'
import UiErrorState from '@/components/ui/UiErrorState.vue'
import UiField from '@/components/ui/UiField.vue'
import UiIcon from '@/components/ui/UiIcon.vue'
import UiLink from '@/components/ui/UiLink.vue'
import UiListToolbar from '@/components/ui/UiListToolbar.vue'
import UiPageHeader from '@/components/ui/UiPageHeader.vue'
import UiRowActions from '@/components/ui/UiRowActions.vue'
import type { UiMenuAction } from '@/utils/ui/menu'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiSchemaTableHead from '@/components/ui/UiSchemaTableHead.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import schema from '@/views/OrdersListView.schema'
import UiText from '@/components/ui/UiText.vue'
import { Icon } from '@/lib/icons'
import { ORDER_STATUS_OPTIONS } from '@/lib/constants'
import { formatDate } from '@/lib/format'
import { formatPlainAmount } from '@/lib/money'
import { OrderStatus } from '@/types/order'
import type { OrderListFilters, OrderListItem } from '@/types/order'
import { orderStatusTone, statusLabel } from '@/lib/tones'
import { useOrdersStore } from '@/stores/orders'
import { usePluginsStore } from '@/stores/plugins'
import { clientPath, orderPath } from '@/lib/routes'
import { schemaHeader } from '@/lib/schemaHeader'
import { useListQuery } from '@/composables/useListQuery'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiTone } from '@/utils/ui/tone'
import { UiActionKind } from '@/utils/ui/actions'
import { headerAction } from '@/utils/ui/actionBar'
import type { UiHeaderAction } from '@/utils/ui/actionBar'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiSize } from '@/utils/ui/size'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'

const { t } = useI18n()

/** The header actions, each with its icon; on a phone only the primary one stays a button. */
const headerActions = computed<UiHeaderAction[]>(() => [
  headerAction(UiActionKind.View, { label: t('orders.ordersList.reviewQueue'), variant: UiButtonVariant.Secondary, testid: 'orders-review-queue', onSelect: showReviewQueue }),
])

const store = useOrdersStore()

/** Names a stored payment method: a built-in one translated, a gateway plugin's id by the plugin's name. */
const { paymentMethodLabel, loadPaymentMethodNames } = usePluginsStore()

// The plugin names are read once the screen is up; until then a gateway shows its stored id.
onMounted(loadPaymentMethodNames)

/** The filter fields the dialog edits; each is one query key and one `OrderListFilters` member. */
const FilterKey = {
  Status: 'status',
} as const

/** The search text, the status filter and the page of the list, kept in the address. */
const { draft, search, appliedSearch, page, activeCount, apply, reset, cancel, remove, clearAll, setPage, narrowed, loadOnChange, enumOf, chipsOf }
  = useListQuery(Object.values(FilterKey))

/** The status in the address as an order status, undefined when none is set or the value is not one. */
const statusOfAddress = enumOf(FilterKey.Status, OrderStatus)

/** What the address narrows the list by, as the store sends it to the API. */
const filters = computed<OrderListFilters>(() => ({
  search: appliedSearch.value,
  status: statusOfAddress.value,
}))

/** The applied status as a removable chip, none while the list is not filtered. */
const chips = chipsOf(() => [
  {
    key: FilterKey.Status,
    label: t('shared.status'),
    value: statusOfAddress.value === undefined ? undefined : statusLabel(ORDER_STATUS_OPTIONS, statusOfAddress.value),
  },
])

/** The outcome line of the last accept or cancel. */
const feedback = useOutcomeToast()

/** The order waiting for the cancel confirmation, null when the prompt is closed. */
const cancelling = ref<number | null>(null)

/** True while an accept or cancel is in flight. */
const processing = ref(false)

/**
 * Runs one order command, shows its outcome and reloads the list on success.
 *
 * @param command - The store call to run.
 * @param successKey - Locale key of the success sentence.
 * @returns True when the API accepted the command, once the reload has settled.
 */
const runCommand = async (command: () => Promise<boolean>, successKey: string): Promise<boolean> => {
  processing.value = true
  const ok = await command()
  processing.value = false
  if (ok) {
    feedback.show(t(successKey), false)
    await load()
  } else {
    feedback.show(store.actionError ?? t('errors.noAnswer'), true)
  }
  return ok
}

/**
 * Loads the page the address names with the filters and search it holds.
 *
 * @returns True when loaded; false when refused (see `store.error`).
 */
const load = (): Promise<boolean> => store.fetchAll(page.value, filters.value)

// Every change of a filter, the search or the page loads the list the address names.
loadOnChange(load)

/** True while the first load is in flight and there are no rows yet; the toolbar and the table then keep their layout. */
const initialLoading = computed<boolean>(() => store.loading && store.orders.length === 0)

/**
 * Shows the queue of orders held for fraud review: puts that status in the address.
 *
 * @returns Resolves when the address has changed.
 */
const showReviewQueue = async (): Promise<void> => {
  draft.value.status = OrderStatus.UnderReview
  await apply()
}

/**
 * Accepts a pending order, then reloads the list.
 *
 * @param id - The order primary key.
 * @returns Resolves when the list has been refreshed.
 */
const accept = async (id: number): Promise<void> => {
  const ok = await runCommand(() => store.acceptOrder(id), 'orders.ordersList.orderAccepted')
  if (ok && store.unfulfilledLines.length > 0) {
    feedback.show(t('orders.fulfillment.acceptedWithFailedLines', { lines: store.unfulfilledLineNames }), true)
  }
}

/**
 * Cancels the order the operator confirmed, then reloads the list.
 *
 * @returns Resolves when the list has been refreshed.
 */
const confirmCancel = async (): Promise<void> => {
  const id = cancelling.value
  if (id === null) {
    return
  }
  await runCommand(() => store.cancelOrder(id), 'orders.ordersList.orderCancelled')
  cancelling.value = null
}

/** Closes the cancel confirmation; ignored while the cancel runs. */
const dismissCancel = (): void => {
  if (!processing.value) {
    cancelling.value = null
  }
}

/**
 * The row actions of an order: accept a pending one, open its detail as a real link, and cancel a
 * pending one last (confirmed first). A settled order only offers the detail link.
 *
 * @param order - The order of the row.
 * @returns The action list passed to UiRowActions.
 */
const orderActions = (order: OrderListItem): UiMenuAction[] => {
  const pending = order.status === OrderStatus.Pending
  /**
   * Accepts this pending order.
   *
   * @returns Nothing.
   */
  const onAccept = (): void => {
    void accept(order.id)
  }
  /**
   * Asks for confirmation before this order is cancelled.
   *
   * @returns Nothing.
   */
  const onCancel = (): void => {
    cancelling.value = order.id
  }
  return [
    ...(pending ? [{ label: t('orders.accept'), icon: Icon.CheckCircle, testid: `orders-accept-${order.id}`, onSelect: onAccept }] : []),
    { label: t('shared.view'), icon: Icon.Eye, testid: `orders-view-${order.id}`, to: orderPath(order.id) },
    ...(pending ? [{ label: t('shared.cancel'), icon: Icon.Close, testid: `orders-cancel-${order.id}`, danger: true, onSelect: onCancel }] : []),
  ]
}
</script>

<template>
  <UiStack>
    <UiPageHeader :actions="headerActions"
      v-bind="schemaHeader(schema, t)"
      data-testid="orders-header"
    >
    </UiPageHeader>

    <UiListToolbar
      v-model:search="search"
      search-testid="orders-search"
      :search-placeholder="t('orders.ordersList.searchOrders')"
      :active-count="activeCount"
      :chips="chips"
      :loading="initialLoading"
      @apply="apply"
      @reset="reset"
      @cancel="cancel"
      @remove="remove"
      @clear="clearAll"
    >
      <UiField :label="t('shared.status')">
        <template #default="{ id }">
          <UiSelect
            :id="id"
            v-model="draft.status"
            :options="ORDER_STATUS_OPTIONS"
            :placeholder="t('shared.any')"
            data-testid="orders-filter-status"
          />
        </template>
      </UiField>
    </UiListToolbar>


    <UiErrorState
      v-if="store.error"
      :message="store.error"
      :loading="store.loading"
      testid="orders-error"
      @retry="load"
    />

    <UiDataTable
      v-else
      :loading="initialLoading"
      :empty="!store.loading && store.orders.length === 0"
      :page="page"
      :total="store.totalCount"
      :page-size="store.pageSize"
      pagination-testid="orders-pagination"
      data-testid="orders-table"
      @update:page="setPage"
    >
      <UiSchemaTableHead :columns="schema.table.columns" />
      <UiTableBody>
        <UiTableRow
          v-for="order in store.orders"
          :key="order.id"
          hoverable
          :data-testid="`orders-row-${order.id}`"
        >
          <UiTableCell>{{ order.orderNumber }}</UiTableCell>
          <UiTableCell>
            <UiLink :variant="UiButtonVariant.Link" :to="clientPath(order.clientId)" :data-testid="`orders-client-${order.id}`">
              {{ order.clientName }}
            </UiLink>
          </UiTableCell>
          <UiTableCell>
            <UiStack :direction="UiDirection.Row" :gap="UiGap.Xs" :align="UiAlignItems.Center" wrap>
              <UiBadge :tone="orderStatusTone(order.status)" small>
                {{ statusLabel(ORDER_STATUS_OPTIONS, order.status) }}
              </UiBadge>
              <UiBadge
                v-if="order.fraudScore !== null"
                :tone="UiTone.Danger"
                small
                :data-testid="`orders-fraud-score-${order.id}`"
              >
                {{ order.fraudScore }}
              </UiBadge>
              <UiText v-if="order.failedLineCount > 0" :tone="UiTextTone.Muted" :size="UiTextSize.Xs" :data-testid="`orders-failed-lines-${order.id}`">
                {{ t('orders.ordersList.failedLines', { count: order.failedLineCount }) }}
              </UiText>
              <UiText
                v-else-if="order.status === OrderStatus.Incomplete"
                :tone="UiTextTone.Muted"
                :size="UiTextSize.Xs"
                :data-testid="`orders-needs-attention-${order.id}`"
              >
                {{ t('orders.ordersList.needsAttention') }}
              </UiText>
            </UiStack>
          </UiTableCell>
          <UiTableCell muted>{{ order.ipAddress ?? '-' }}</UiTableCell>
          <UiTableCell>{{ paymentMethodLabel(order.paymentMethod) }}</UiTableCell>
          <UiTableCell numeric>{{ formatPlainAmount(order.total, order.currency) }}</UiTableCell>
          <UiTableCell numeric muted>{{ order.itemCount }}</UiTableCell>
          <UiTableCell muted>{{ formatDate(order.createdAt) }}</UiTableCell>
          <UiTableCell actions>
            <UiRowActions :actions="orderActions(order)" :testid="`orders-actions-${order.id}`" />
          </UiTableCell>
        </UiTableRow>
      </UiTableBody>
      <template #empty>
        <UiEmptyState
          :title="narrowed ? t('orders.ordersList.noOrdersMatchYourFilters') : t('orders.ordersList.noOrdersFound')"
          data-testid="orders-empty"
        >
          <template #icon>
            <UiIcon :markup="Icon.Clipboard" :size="UiSize.Lg" />
          </template>
          <template v-if="activeCount > 0" #actions>
            <UiButton :variant="UiButtonVariant.Link" data-testid="orders-clear-filters" @click="clearAll">
              {{ t('shared.clearFilters') }}
            </UiButton>
          </template>
        </UiEmptyState>
      </template>
    </UiDataTable>

    <UiDialog
      :open="cancelling !== null"
      :variant="UiDialogVariant.Confirm"
      :title="t('orders.ordersList.confirmCancelTitle')"
      :message="t('orders.ordersList.confirmCancelMessage')"
      :confirm-label="t('orders.cancelOrder')"
      :loading="processing"
      :tone="UiTone.Danger"
      @confirm="confirmCancel"
      @close="dismissCancel"
    />
  </UiStack>
</template>
