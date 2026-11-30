<script setup lang="ts">
/**
 * Admin Tax Rules settings view: a search box, the filter dialog with its removable chips, and a paged table of tax
 * rules (name, country or default rule, region, type, audience, rate and status) with create and edit on their own pages, and delete.
 *
 * The search text, the enabled filter and the page live in the address (`useListQuery`), so a reload, a shared link
 * and the back button restore the same list, and the API applies them before it pages. A result banner reports a delete,
 * which a confirmation dialog guards; a delete reads the page the address names again. The tax settings card above the list
 * holds the switches for adding tax to new invoices and for prices that include tax.
 */
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import TaxSettingsCard from '@/components/settings/TaxSettingsCard.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiEmptyState from '@/components/ui/UiEmptyState.vue'
import UiErrorState from '@/components/ui/UiErrorState.vue'
import UiField from '@/components/ui/UiField.vue'
import UiIcon from '@/components/ui/UiIcon.vue'
import UiListToolbar from '@/components/ui/UiListToolbar.vue'
import UiPageHeader from '@/components/ui/UiPageHeader.vue'
import UiRowActions from '@/components/ui/UiRowActions.vue'
import type { UiMenuAction } from '@/utils/ui/menu'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStatusBadge from '@/components/ui/UiStatusBadge.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiSchemaTableHead from '@/components/ui/UiSchemaTableHead.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import { useListQuery } from '@/composables/useListQuery'
import { useOutcomeToast } from '@/composables/useOutcomeToast'
import { ENABLED_FILTER_OPTIONS } from '@/lib/constants'
import { enabledOfFilter } from '@/lib/enabledFilter'
import { Icon } from '@/lib/icons'
import { AppRoute, createPath, editPath } from '@/lib/routes'
import { reportCountryName } from '@/lib/reportsCountry'
import { statusLabel } from '@/lib/tones'
import { schemaHeader } from '@/lib/schemaHeader'
import { useSettingsStore } from '@/stores/settings'
import { useTaxRulesStore } from '@/stores/taxRules'
import { EnabledFilter } from '@/types/enabledfilter'
import type { TaxRuleDto, TaxRuleListFilters } from '@/types/taxrule'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { UiTableDensity } from '@/utils/ui/injection'
import { UiSize } from '@/utils/ui/size'
import schema from '@/views/TaxRulesView.schema'
import { UiTone } from '@/utils/ui/tone'
import { UiActionKind } from '@/utils/ui/actions'
import { headerAction } from '@/utils/ui/actionBar'
import type { UiHeaderAction } from '@/utils/ui/actionBar'

const { t, locale } = useI18n()

/** The header actions, each with its icon; on a phone only the primary one stays a button. */
const headerActions = computed<UiHeaderAction[]>(() => [
  headerAction(UiActionKind.Add, { label: t('taxRules.addRule'), variant: UiButtonVariant.Primary, testid: 'tax-rules-add', to: createPath(AppRoute.SettingsTaxRules) }),
])

/** The filter field the dialog edits; it is one query key and one `TaxRuleListFilters` member. */
const FilterKey = {
  Enabled: 'enabled',
} as const

/** Tax rules store: the page, the loading flag and the refusal sentences. */
const store = useTaxRulesStore()

/** Settings store: the rows the tax settings card reads and writes. */
const settingsStore = useSettingsStore()

onMounted(settingsStore.fetchSettings)

/** The enabled filter, the search text and the page of the list, kept in the address. */
const { draft, search, appliedSearch, page, activeCount, apply, reset, cancel, remove, clearAll, setPage, narrowed, loadOnChange, stepBackWhenEmpty, enumOf, chipsOf }
  = useListQuery(Object.values(FilterKey))

/** Enabled-state filter options; the empty value means any. */
const enabledOptions = computed(() => [{ value: '', label: t('shared.any') }, ...ENABLED_FILTER_OPTIONS])

/** The enabled state in the address as a filter choice, undefined when none is set or the value is not one. */
const enabledOfAddress = enumOf(FilterKey.Enabled, EnabledFilter)

/** What the address narrows the list by, as the store sends it to the API. */
const filters = computed<TaxRuleListFilters>(() => ({
  search: appliedSearch.value,
  enabled: enabledOfFilter(enabledOfAddress.value),
}))

/** One chip per applied filter, with the value as the operator reads it. */
const chips = chipsOf(() => [
  {
    key: FilterKey.Enabled,
    label: t('shared.status'),
    value: enabledOfAddress.value === undefined ? undefined : statusLabel(ENABLED_FILTER_OPTIONS, enabledOfAddress.value),
  },
])

/**
 * Loads the page the address names with the filter and search it holds.
 *
 * @returns True when loaded; false when refused (see `store.error`).
 */
const load = (): Promise<boolean> => store.fetchAll(page.value, filters.value)

// Every change of the filter, the search or the page loads the list the address names.
loadOnChange(load)

/** Whether the current page has any rule to list. */
const hasRows = computed<boolean>(() => store.taxRules.length > 0)

/** True while the first load is in flight and there are no rows yet; the toolbar and the table then keep their layout. */
const initialLoading = computed<boolean>(() => store.loading && !hasRows.value)

/** The result banner for a delete. */
const banner = useOutcomeToast()

/** The rule pending a delete confirmation, or null when the dialog is closed. */
const deleteTarget = ref<TaxRuleDto | null>(null)

/** True while a delete request is in flight. */
const deleting = ref(false)

/**
 * Deletes the rule the dialog asked about, reports the outcome and reloads the page. When the delete emptied the last
 * page, the list steps back to the page before it.
 */
const confirmDelete = async (): Promise<void> => {
  if (deleteTarget.value === null) {
    return
  }
  deleting.value = true
  const removed = await store.remove(deleteTarget.value.id)
  deleting.value = false
  deleteTarget.value = null
  if (removed) {
    banner.show(t('taxRules.toasts.deleted'), false)
    await load()
    await stepBackWhenEmpty(!hasRows.value)
  } else if (store.actionError) {
    banner.show(store.actionError, true)
  }
}

/** Closes the delete confirmation; ignored while the delete runs. */
const dismissDelete = (): void => {
  if (!deleting.value) {
    deleteTarget.value = null
  }
}

/**
 * The row actions of a rule: edit, and delete last (it opens the confirmation).
 *
 * @param rule - The row.
 * @returns The action list passed to UiRowActions.
 */
const ruleActions = (rule: TaxRuleDto): UiMenuAction[] => [
  {
    label: t('shared.edit'),
    icon: Icon.Edit,
    testid: `tax-rule-edit-${rule.id}`,
    to: editPath(AppRoute.SettingsTaxRules, rule.id),
  },
  {
    label: t('shared.delete'),
    icon: Icon.Trash,
    testid: `tax-rule-delete-${rule.id}`,
    danger: true,
    /**
     * Stages this rule for the delete confirmation.
     *
     * @returns Nothing.
     */
    onSelect: (): void => {
      deleteTarget.value = rule
    },
  },
]
</script>

<template>
  <UiStack data-testid="tax-rules-view">
    <UiPageHeader :actions="headerActions" v-bind="schemaHeader(schema, t)">
    </UiPageHeader>


    <!-- A refused settings load is said, never hidden: the card would otherwise claim the rows are not seeded. -->
    <UiErrorState
      v-if="settingsStore.error"
      :message="settingsStore.error"
      :loading="settingsStore.loading"
      testid="tax-rules-settings-error"
      @retry="settingsStore.fetchSettings()"
    />
    <TaxSettingsCard v-else-if="settingsStore.settings.length > 0" :settings="settingsStore.settings" :save="settingsStore.saveSetting" />

    <UiListToolbar
      v-model:search="search"
      search-testid="tax-rules-search"
      :search-placeholder="t('taxRules.searchPlaceholder')"
      :active-count="activeCount"
      :chips="chips"
      :loading="initialLoading"
      @apply="apply"
      @reset="reset"
      @cancel="cancel"
      @remove="remove"
      @clear="clearAll"
    >
      <UiStack>
        <UiField :label="t('shared.status')">
          <template #default="{ id }">
            <UiSelect
              :id="id"
              v-model="draft.enabled"
              :options="enabledOptions"
              :placeholder="t('shared.any')"
              data-testid="tax-rules-filter-enabled"
            />
          </template>
        </UiField>
      </UiStack>
    </UiListToolbar>

    <UiErrorState
      v-if="store.error"
      :message="store.error"
      :loading="store.loading"
      testid="tax-rules-error"
      @retry="load"
    />

    <UiDataTable
      v-else
      :density="UiTableDensity.Comfortable"
      :loading="initialLoading"
      :empty="!store.loading && !hasRows"
      :page="page"
      :total="store.totalCount"
      :page-size="store.pageSize"
      pagination-testid="tax-rules-pagination"
      data-testid="tax-rules-table"
      @update:page="setPage"
    >
        <UiSchemaTableHead :columns="schema.table.columns" />
        <UiTableBody>
          <UiTableRow
            v-for="rule in store.taxRules"
            :key="rule.id"
            hoverable
            :data-testid="`tax-rule-row-${rule.id}`"
          >
            <UiTableCell strong>{{ rule.name }}</UiTableCell>
            <UiTableCell muted>{{ rule.country === null ? t('taxRules.defaultRule') : reportCountryName(rule.country, locale) }}</UiTableCell>
            <UiTableCell muted>{{ rule.region ?? t('taxRules.wholeCountry') }}</UiTableCell>
            <UiTableCell muted>{{ t(`taxRules.types.${rule.type}`) }}</UiTableCell>
            <UiTableCell muted>{{ t(`taxRules.audiences.${rule.appliesTo}`) }}</UiTableCell>
            <UiTableCell numeric muted>{{ rule.ratePercent }}%</UiTableCell>
            <UiTableCell>
              <UiStatusBadge
                :state="rule.isEnabled"
                :on-label="t('taxRules.enabledBadge')"
                :off-label="t('taxRules.disabledBadge')"
              />
            </UiTableCell>
            <UiTableCell actions>
              <UiRowActions :actions="ruleActions(rule)" :testid="`tax-rule-actions-${rule.id}`" />
            </UiTableCell>
          </UiTableRow>
        </UiTableBody>
      <template #empty>
        <UiEmptyState
          :title="narrowed ? t('taxRules.noMatches') : t('taxRules.empty')"
          data-testid="tax-rules-empty"
        >
          <template #icon>
            <UiIcon :markup="Icon.Dollar" :size="UiSize.Lg" />
          </template>
          <template v-if="activeCount > 0" #actions>
            <UiButton :variant="UiButtonVariant.Link" data-testid="tax-rules-clear-empty" @click="clearAll">
              {{ t('shared.clearFilters') }}
            </UiButton>
          </template>
        </UiEmptyState>
      </template>
    </UiDataTable>

    <!-- Delete confirmation -->
    <UiDialog
      v-if="deleteTarget"
      :variant="UiDialogVariant.Confirm"
      :title="t('taxRules.deleteModal.title')"
      :message="t('taxRules.deleteModal.message', { name: deleteTarget.name })"
      :confirm-label="t('shared.delete')"
      :loading="deleting"
      :tone="UiTone.Danger"
      @confirm="confirmDelete"
      @close="dismissDelete"
    />
  </UiStack>
</template>
