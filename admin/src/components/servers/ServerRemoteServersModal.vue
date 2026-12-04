<script setup lang="ts">
/**
 * Read-only view of the servers a virtual server platform holds, set against the host's services.
 *
 * Each row says how a server stands: linked to a service, unlinked (the platform holds it and no service points at it) or a
 * service missing remotely (a service points at a server the platform does not hold). Nothing is changed on either side: what
 * to do about a difference is the operator's. A platform that cannot list its servers, or a server no virtual server plugin
 * serves, is a neutral "not supported" state and never an error. The request and its refusals belong to the servers store.
 */
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useServersStore } from '@/stores/servers'
import { VIRTUAL_SERVER_LINK_KEYS, VIRTUAL_SERVER_LINK_TONES, VIRTUAL_SERVER_STATUS_KEYS, virtualServerPlanName } from '@/lib/servers'
import { EMPTY_VALUE } from '@/lib/format'
import type { VirtualServerReconciliationRowDto } from '@/types/server'
import { VirtualServerUnavailableCode } from '@/types/serverenums'
import type { VirtualServerLinkState } from '@/types/serverenums'
import { UiTableDensity } from '@/utils/ui/injection'
import { UiCardRole, UiColumnSize } from '@/utils/ui/table'
import { UiDialogSize } from '@/utils/ui/dialog'
import { UiGap } from '@/utils/ui/layout'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiEmptyState from '@/components/ui/UiEmptyState.vue'
import UiLoader from '@/components/ui/UiLoader.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiTableHead from '@/components/ui/UiTableHead.vue'
import UiTableHeader from '@/components/ui/UiTableHeader.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import UiText from '@/components/ui/UiText.vue'

/** Translation function. */
const { t } = useI18n()

/** Props for ServerRemoteServersModal. */
const props = defineProps<{
  /** The platform server whose servers are listed. */
  serverId: number
  /** Its display name, for the title. */
  serverName: string
}>()

/** Events emitted by ServerRemoteServersModal. */
const emit = defineEmits<{
  /** Emitted when the dialog closes. */
  close: []
}>()

/** The servers store: owns the request and the refusal. */
const store = useServersStore()

/** The comparison rows, null until the platform answered. */
const rows = ref<VirtualServerReconciliationRowDto[] | null>(null)

/** True once the first read has ended, answered or not. */
const settled = ref(false)

/** True while the platform answers the first read. */
const loading = computed<boolean>(() => !settled.value)

/** True when the platform cannot list its servers or no virtual server plugin serves the server: neither is a failure. */
const unavailable = computed<boolean>(() =>
  rows.value === null
  && (store.virtualServerCode === VirtualServerUnavailableCode.NotSupported
    || store.virtualServerCode === VirtualServerUnavailableCode.NotVirtualServer),
)

/** The API's sentence when the read failed for any other reason, null otherwise. */
const failure = computed<string | null>(() => (settled.value && rows.value === null && !unavailable.value ? store.virtualServerError : null))

/**
 * The tone of a row's state badge.
 *
 * @param state - How the server and the service stand to each other.
 * @returns The badge tone.
 */
const toneOf = (state: VirtualServerLinkState): UiTone => VIRTUAL_SERVER_LINK_TONES[state]

/** The names people see for the platform's plans, by the plan name a server lists; empty until read or when the platform lists none. */
const planNames = ref<Map<string, string>>(new Map())

/**
 * The plan of a server as people read it: the platform's display name for it when it gives one, else the plan as listed.
 *
 * @param plan - The plan the platform lists for the server, or null.
 * @returns The name to show, or the empty marker when the platform does not say.
 */
const planLabel = (plan: string | null): string => (plan === null ? EMPTY_VALUE : planNames.value.get(plan) ?? plan)

onMounted(async () => {
  rows.value = await store.fetchVirtualServerRemoteServers(props.serverId)
  settled.value = true
  if (rows.value !== null) {
    const catalog = await store.fetchVirtualServerCatalog(props.serverId)
    planNames.value = new Map((catalog?.plans ?? []).map(plan => [plan.name, virtualServerPlanName(plan)]))
  }
})
</script>

<template>
  <UiDialog :title="t('servers.remote.title', { name: props.serverName })" :size="UiDialogSize.Lg" @close="emit('close')">
    <UiStack :gap="UiGap.Md" :aria-busy="loading ? 'true' : undefined" data-testid="server-remote-body">
      <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('servers.remote.note') }}</UiText>

      <UiLoader v-if="loading" show-label data-testid="server-remote-loading" />

      <UiEmptyState v-else-if="unavailable" :title="t('servers.remote.unsupported')" data-testid="server-remote-unsupported" />

      <UiAlert v-else-if="failure" :variant="UiTone.Danger" data-testid="server-remote-error">{{ failure }}</UiAlert>

      <UiEmptyState v-else-if="rows !== null && rows.length === 0" :title="t('servers.remote.empty')" data-testid="server-remote-empty" />

      <UiDataTable v-else-if="rows !== null" :density="UiTableDensity.Compact" data-testid="server-remote-table">
        <UiTableHead>
          <UiTableRow>
            <UiTableHeader :size="UiColumnSize.Auto" :card-role="UiCardRole.Control">{{ t('servers.remote.colState') }}</UiTableHeader>
            <UiTableHeader>{{ t('servers.remote.colName') }}</UiTableHeader>
            <UiTableHeader :size="UiColumnSize.Narrow">{{ t('servers.remote.colStatus') }}</UiTableHeader>
            <UiTableHeader>{{ t('servers.remote.colPlan') }}</UiTableHeader>
            <UiTableHeader :size="UiColumnSize.Narrow">{{ t('servers.remote.colService') }}</UiTableHeader>
          </UiTableRow>
        </UiTableHead>
        <UiTableBody>
          <UiTableRow v-for="row in rows" :key="`${row.state}-${row.provisioningRef}`" :data-testid="`server-remote-row-${row.provisioningRef}`">
            <UiTableCell>
              <UiBadge :tone="toneOf(row.state)" small :data-testid="`server-remote-state-${row.provisioningRef}`">{{ t(VIRTUAL_SERVER_LINK_KEYS[row.state]) }}</UiBadge>
            </UiTableCell>
            <UiTableCell strong>{{ row.name ?? row.provisioningRef }}</UiTableCell>
            <UiTableCell muted>{{ row.status === null ? EMPTY_VALUE : t(VIRTUAL_SERVER_STATUS_KEYS[row.status]) }}</UiTableCell>
            <UiTableCell muted>{{ planLabel(row.plan) }}</UiTableCell>
            <UiTableCell muted>{{ row.serviceId === null ? EMPTY_VALUE : t('servers.remote.serviceNumber', { id: row.serviceId }) }}</UiTableCell>
          </UiTableRow>
        </UiTableBody>
      </UiDataTable>
    </UiStack>
  </UiDialog>
</template>
