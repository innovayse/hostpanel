<template>
  <UiStack direction="row" align="center" justify="between" wrap data-testid="service-header">
    <UiStack direction="row" align="center" class="min-w-0 max-w-full">
      <UiTile :icon="Server" tone="primary" size="xl" />
      <UiStack gap="none" class="min-w-0">
        <UiHeading :level="1" size="subsection">{{ service.productName }}</UiHeading>
        <UiText size="sm" tone="muted" class="break-all">{{ service.domain || $t('client.dashboard.noDomain') }}</UiText>
      </UiStack>
    </UiStack>
    <UiStack direction="row" align="center" gap="sm">
      <UiButton
        v-if="canLogin"
        variant="primary"
        size="sm"
        :loading="ssoLoading"
        class="hidden sm:flex"
        data-testid="service-panel-login"
        @click="emit('panel')"
      >
        <ClientServicesServicePanelIcon v-if="!ssoLoading" :service="service" :fallback="Monitor" class="mr-1.5" />
        {{ $t('client.services.actionOpenPanel') }}
      </UiButton>
      <ClientServicesTrialBadge :service="service" />
      <ClientStatusBadge :status="service.status" />
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * ServiceHeader. The title row of the service detail page: icon, plan name, domain, a "log in
 * to the control panel" button for an active service on a known server, and the status badge.
 */
import { computed } from 'vue'
import { Monitor, Server } from 'lucide-vue-next'
import type { ClientService } from '~/types/clientservice'
import { Permission } from '~/types/permission'
import { useClientStore } from '~/stores/client'
import { canSignInToControlPanel } from '~/utils/controlPanel'

/** Props of ServiceHeader. */
interface Props {
  /** The service being shown. */
  service: ClientService
  /** Whether the control-panel sign-in is in flight. */
  ssoLoading: boolean
}

/** The props of the component. */
const props = defineProps<Props>()

/** Events the component raises. */
const emit = defineEmits<{
  /** The reader asked to sign in to the control panel. */
  panel: []
}>()

/** The client store, which knows what the signed-in person may do. */
const store = useClientStore()

/** Whether the control-panel button is offered: an active service on a known server, to a person allowed single sign-on. */
const canLogin = computed(() => canSignInToControlPanel(props.service, store.mayDo(Permission.AllowSingleSignOn)))
</script>
