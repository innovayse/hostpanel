<template>
  <UiCard v-if="isVirtualServer" data-testid="service-server-actions">
    <UiCardHeader :title="$t('client.services.serverActions.title')" :icon="Power">
      <UiBadge v-if="usage?.state" :variant="STATE_TONES[usage.state]" rounded data-testid="server-state">
        {{ $t(`client.services.serverActions.state.${usage.state}`) }}
      </UiBadge>
    </UiCardHeader>

    <UiStack gap="lg">
      <UiAlert v-if="error" variant="error" data-testid="server-actions-error">{{ error }}</UiAlert>

      <!-- A server with no root password: nothing to show or reset, only the key it was ordered with. -->
      <UiAlert
        v-if="sshKeyOnly"
        variant="info"
        :title="$t('client.services.serverActions.sshKeyOnly.title')"
        data-testid="server-ssh-key-only"
      >
        {{ $t('client.services.serverActions.sshKeyOnly.notice') }}
      </UiAlert>

      <!-- The console in endpoint form: shown once, the password masked until revealed; cleared when dismissed or the page is left. -->
      <UiAlert
        v-if="consoleEndpoint"
        variant="warning"
        :title="$t('client.services.serverActions.consoleEndpoint.title')"
        data-testid="server-console-endpoint"
      >
        <UiStack gap="sm">
          <UiText size="sm">{{ $t('client.services.serverActions.consoleEndpoint.notice') }}</UiText>
          <UiKeyValue
            :label="$t('client.services.serverActions.consoleEndpoint.protocol')"
            :value="$t(`client.services.serverActions.consoleEndpoint.protocols.${consoleEndpoint.protocol}`)"
            data-testid="server-console-protocol"
          />
          <UiKeyValue :label="$t('client.services.serverActions.consoleEndpoint.host')" :value="consoleEndpoint.host" data-testid="server-console-host" />
          <UiKeyValue :label="$t('client.services.serverActions.consoleEndpoint.port')" :value="String(consoleEndpoint.port)" data-testid="server-console-port" />
          <UiStack v-if="consoleEndpoint.password" gap="xs">
            <UiText size="xs" tone="subtle">{{ $t('client.services.serverActions.consoleEndpoint.password') }}</UiText>
            <UiStack direction="row" gap="sm" align="center">
              <UiCodeBlock class="min-w-0 flex-1 select-all break-all" data-testid="server-console-password">{{ consolePasswordText }}</UiCodeBlock>
              <UiIconButton
                :label="showConsolePassword ? $t('client.services.serverActions.consoleEndpoint.hide') : $t('client.services.serverActions.consoleEndpoint.show')"
                :icon="showConsolePassword ? EyeOff : Eye"
                size="sm"
                testid="server-console-password-toggle"
                @click="showConsolePassword = !showConsolePassword"
              />
              <UiCopyButton
                :value="consoleEndpoint.password"
                :label="$t('common.copy')"
                :copied-label="$t('common.copied')"
                testid="server-console-password-copy"
              />
            </UiStack>
          </UiStack>
          <UiStack direction="row">
            <UiButton variant="outline" size="sm" data-testid="server-console-endpoint-dismiss" @click="closeConsoleEndpoint">
              {{ $t('client.services.serverActions.consoleEndpoint.dismiss') }}
            </UiButton>
          </UiStack>
        </UiStack>
      </UiAlert>

      <!-- The new root password: shown here once, cleared when dismissed or when the page is left. -->
      <UiAlert
        v-if="rootPassword"
        variant="warning"
        :title="$t('client.services.serverActions.password.title')"
        data-testid="server-root-password-box"
      >
        <UiStack gap="sm">
          <UiText size="sm">{{ $t('client.services.serverActions.password.notice') }}</UiText>
          <UiStack direction="row" gap="sm" align="center">
            <UiCodeBlock class="min-w-0 flex-1 select-all break-all" data-testid="server-root-password">{{ rootPassword }}</UiCodeBlock>
            <UiCopyButton
              :value="rootPassword"
              :label="$t('common.copy')"
              :copied-label="$t('common.copied')"
              testid="server-root-password-copy"
            />
          </UiStack>
          <UiStack direction="row">
            <UiButton variant="outline" size="sm" data-testid="server-root-password-dismiss" @click="dismissRootPassword">
              {{ $t('client.services.serverActions.password.dismiss') }}
            </UiButton>
          </UiStack>
        </UiStack>
      </UiAlert>

      <UiStack v-if="hasPowerActions" gap="sm" data-testid="server-power">
        <UiText weight="semibold">{{ $t('client.services.serverActions.powerTitle') }}</UiText>
        <UiStack direction="row" wrap gap="sm">
          <UiButton
            v-if="offered[VirtualServerAction.Start]"
            variant="primary"
            size="sm"
            :loading="running === VirtualServerAction.Start"
            :disabled="busy"
            data-testid="server-action-start"
            @click="start"
          >
            <Play :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.services.serverActions.actions.start') }}
          </UiButton>
          <UiButton
            v-if="offered[VirtualServerAction.Stop]"
            variant="secondary"
            size="sm"
            :loading="running === VirtualServerAction.Stop"
            :disabled="busy"
            data-testid="server-action-stop"
            @click="ask(VirtualServerAction.Stop)"
          >
            <Square :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.services.serverActions.actions.stop') }}
          </UiButton>
          <UiButton
            v-if="offered[VirtualServerAction.Reboot]"
            variant="secondary"
            size="sm"
            :loading="running === VirtualServerAction.Reboot"
            :disabled="busy"
            data-testid="server-action-reboot"
            @click="ask(VirtualServerAction.Reboot)"
          >
            <RotateCw :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.services.serverActions.actions.reboot') }}
          </UiButton>
          <UiButton
            v-if="offered[VirtualServerAction.ForcePowerOff]"
            variant="secondary"
            size="sm"
            :loading="running === VirtualServerAction.ForcePowerOff"
            :disabled="busy"
            data-testid="server-action-force-power-off"
            @click="ask(VirtualServerAction.ForcePowerOff)"
          >
            <Power :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.services.serverActions.actions.forcePowerOff') }}
          </UiButton>
        </UiStack>
      </UiStack>

      <UiStack v-if="offered[VirtualServerAction.Rebuild]" gap="sm" data-testid="server-rebuild">
        <UiText weight="semibold">{{ $t('client.services.serverActions.rebuildTitle') }}</UiText>
        <UiText size="sm" tone="muted">{{ $t('client.services.serverActions.rebuildHint') }}</UiText>
        <UiStack direction="row" wrap gap="sm" align="end">
          <UiStack gap="none" class="min-w-0 flex-1 basis-56">
            <UiSelect
              v-model="selectedImage"
              :label="$t('client.services.serverActions.image')"
              :placeholder="$t('client.services.serverActions.imagePlaceholder')"
              :options="imageOptions"
              :disabled="busy"
              testid="server-rebuild-image"
            />
          </UiStack>
          <UiButton
            variant="danger"
            size="sm"
            :loading="running === VirtualServerAction.Rebuild"
            :disabled="busy || !selectedImage"
            data-testid="server-action-rebuild"
            @click="ask(VirtualServerAction.Rebuild)"
          >
            <Wrench :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.services.serverActions.actions.rebuild') }}
          </UiButton>
        </UiStack>
      </UiStack>

      <UiStack v-if="hasAccessActions" gap="sm" data-testid="server-access">
        <UiText weight="semibold">{{ $t('client.services.serverActions.accessTitle') }}</UiText>
        <UiStack direction="row" wrap gap="sm">
          <UiButton
            v-if="offered[VirtualServerAction.ResetRootPassword]"
            variant="secondary"
            size="sm"
            :loading="running === VirtualServerAction.ResetRootPassword"
            :disabled="busy"
            data-testid="server-action-root-password"
            @click="ask(VirtualServerAction.ResetRootPassword)"
          >
            <KeyRound :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.services.serverActions.actions.resetRootPassword') }}
          </UiButton>
          <UiButton
            v-if="offered[VirtualServerAction.Console]"
            variant="secondary"
            size="sm"
            :loading="running === VirtualServerAction.Console"
            :disabled="busy"
            data-testid="server-action-console"
            @click="openConsole"
          >
            <Terminal :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.services.serverActions.actions.console') }}
          </UiButton>
        </UiStack>
      </UiStack>

      <UiStack v-if="canViewUsage" gap="sm" data-testid="server-usage">
        <UiStack direction="row" justify="between" align="center" gap="sm">
          <UiText weight="semibold">{{ $t('client.services.serverActions.usage.title') }}</UiText>
          <UiButton variant="ghost" size="sm" :loading="usageLoading" data-testid="server-usage-refresh" @click="loadUsage">
            <RefreshCw :size="14" :stroke-width="2" class="mr-1.5" />
            {{ $t('common.refresh') }}
          </UiButton>
        </UiStack>
        <UiAlert v-if="usageError" variant="error" data-testid="server-usage-error">{{ usageError }}</UiAlert>
        <UiGrid v-if="meters.length > 0" cols="2" gap="md">
          <UiStack v-for="reading in meters" :key="reading.meter" gap="xs" data-testid="server-meter">
            <UiStack direction="row" justify="between" gap="sm">
              <UiText :as="UiTextTag.Span" size="xs" tone="subtle">{{ $t(`client.services.serverActions.usage.meters.${reading.meter}`) }}</UiText>
              <UiText :as="UiTextTag.Span" size="xs" tone="subtle" data-testid="server-meter-value">{{ meterText(reading) }}</UiText>
            </UiStack>
            <UiProgress
              v-if="reading.percent !== null"
              :value="reading.percent"
              :label="$t(`client.services.serverActions.usage.meters.${reading.meter}`)"
              :value-text="meterText(reading)"
              :tone="reading.meter === VirtualServerMeter.Bandwidth ? 'secondary' : 'primary'"
            />
          </UiStack>
        </UiGrid>
        <UiText v-else-if="usage && !usageError" size="sm" tone="muted" data-testid="server-usage-empty">
          {{ $t('client.services.serverActions.usage.empty') }}
        </UiText>
        <UiText v-if="usage" size="xs" tone="subtle" data-testid="server-usage-read-at">
          {{ $t('client.services.serverActions.usage.updated', { time: formatDateTime(usage.readAt, locale) }) }}
        </UiText>
      </UiStack>
    </UiStack>

    <UiConfirmDialog
      :open="pending !== null"
      :title="confirmTitle"
      :description="confirmDescription"
      :confirm-label="confirmLabel"
      :variant="confirmVariant"
      :loading="busy"
      @confirm="confirmPending"
      @cancel="pending = null"
    />
  </UiCard>
</template>

<script setup lang="ts">
/**
 * ServiceServerActionsCard. The controls of a virtual server on the service page: power on, off and
 * restart, rebuild from an image, a new root password, the web console and the live usage. The card
 * draws nothing unless the service is a virtual server, and offers only what the service answers it
 * may do; an action the panel refuses as unsupported is taken off for the rest of the visit. Stop,
 * restart, rebuild and the password reset are asked to be confirmed first. The new root password is
 * shown once in a box of its own and is cleared when dismissed or when the page is left. A server with no root password says
 * so (SSH key access only) and offers no password reset; a console in endpoint form (host, port, password) is shown once with its
 * password masked until revealed. The
 * requests, flags and refusals belong to {@link useMyServerActions}.
 */
import { computed, onMounted, ref } from 'vue'
import { Eye, EyeOff, KeyRound, Play, Power, RefreshCw, RotateCw, Square, Terminal, Wrench } from 'lucide-vue-next'
import { useMyServerActions } from '~/composables/useMyServerActions'
import { ActionOutcome } from '~/types/actionoutcome'
import type { VirtualServerMeterReading } from '~/types/virtualserver'
import { VirtualServerAction, VirtualServerMeter, VirtualServerState } from '~/types/virtualserver'
import { formatDateTime } from '~/utils/formatDate'
import { UiConfirmVariant, UiTextTag, UiTone } from '~/utils/ui/enums'
import { virtualServerMeters } from '~/utils/virtualServer'

/** Props of ServiceServerActionsCard. */
interface Props {
  /** The id of the service whose virtual server is controlled. */
  serviceId: string
}

/** The props of the component. */
const props = defineProps<Props>()

/** Translates a key into the active locale, and the locale code the dates are written in. */
const { t, locale } = useI18n()

/** Badge colour of each server state. */
const STATE_TONES: Record<VirtualServerState, `${UiTone}`> = {
  [VirtualServerState.Running]: UiTone.Success,
  [VirtualServerState.Stopped]: UiTone.Default,
  [VirtualServerState.Suspended]: UiTone.Warning,
  [VirtualServerState.Provisioning]: UiTone.Info
}

/** The locale-key stem of the confirmation of each action that asks for one. */
const CONFIRM_KEYS: Partial<Record<VirtualServerAction, string>> = {
  [VirtualServerAction.Stop]: 'stop',
  [VirtualServerAction.Reboot]: 'reboot',
  [VirtualServerAction.ForcePowerOff]: 'forcePowerOff',
  [VirtualServerAction.Rebuild]: 'rebuild',
  [VirtualServerAction.ResetRootPassword]: 'resetRootPassword'
}

/** The server controls of this service. */
const {
  isVirtualServer, sshKeyOnly, canViewUsage, offered, usage, usageError, usageLoading, images, rootPassword, consoleEndpoint, error, running,
  loadCapabilities, loadUsage, loadImages, start, stop, forcePowerOff, reboot, rebuild, resetRootPassword, openConsole, dismissRootPassword,
  dismissConsoleEndpoint
} = useMyServerActions(props.serviceId)

/** Whether the console password is written out; it starts masked every time an endpoint is shown. */
const showConsolePassword = ref(false)

/** The console password as shown: masked until revealed, and the same width either way so the reveal never moves the page. */
const consolePasswordText = computed(() => {
  const password = consoleEndpoint.value?.password ?? ''
  return showConsolePassword.value ? password : '•'.repeat(Math.min(password.length, 24))
})

/**
 * Closes the console endpoint box and masks the password again for the next one.
 *
 * @returns Nothing.
 */
const closeConsoleEndpoint = (): void => {
  showConsolePassword.value = false
  dismissConsoleEndpoint()
}

/** The action waiting for the reader's confirmation. */
const pending = ref<VirtualServerAction | null>(null)

/** The image chosen for a rebuild. */
const selectedImage = ref<string | number | null>(null)

/** Whether any action is in flight, which holds every button. */
const busy = computed(() => running.value !== null)

/** Whether the power group has a button to show. */
const hasPowerActions = computed(() =>
  offered.value[VirtualServerAction.Start] || offered.value[VirtualServerAction.Stop] || offered.value[VirtualServerAction.Reboot]
  || offered.value[VirtualServerAction.ForcePowerOff])

/** Whether the access group has a button to show. */
const hasAccessActions = computed(() => offered.value[VirtualServerAction.ResetRootPassword] || offered.value[VirtualServerAction.Console])

/** The images as the select lists them. */
const imageOptions = computed(() => images.value.map((image) => ({ value: image.id, label: image.name })))

/** The name of the chosen image, for the rebuild confirmation. */
const selectedImageName = computed(() => images.value.find((image) => image.id === selectedImage.value)?.name ?? '')

/** The figures of the last usage reading. */
const meters = computed(() => virtualServerMeters(usage.value))

/** The locale-key stem of the open confirmation. */
const confirmKey = computed(() => (pending.value ? CONFIRM_KEYS[pending.value] ?? '' : ''))

/** Rebuilding, resetting the password and cutting the power are destructive; stop and restart only interrupt. */
const confirmVariant = computed(() =>
  pending.value === VirtualServerAction.Rebuild
  || pending.value === VirtualServerAction.ResetRootPassword
  || pending.value === VirtualServerAction.ForcePowerOff
    ? UiConfirmVariant.Danger
    : UiConfirmVariant.Warning)

/** The question of the open confirmation. */
const confirmTitle = computed(() => (confirmKey.value ? t(`client.services.serverActions.confirm.${confirmKey.value}.title`) : ''))

/** The explanation of the open confirmation; a rebuild names the image that will be installed. */
const confirmDescription = computed(() =>
  confirmKey.value ? t(`client.services.serverActions.confirm.${confirmKey.value}.description`, { image: selectedImageName.value }) : '')

/** The text of the confirm button of the open confirmation. */
const confirmLabel = computed(() => (confirmKey.value ? t(`client.services.serverActions.confirm.${confirmKey.value}.confirm`) : ''))

/**
 * Writes a figure as "used / allowance", or the use alone when there is no allowance.
 *
 * @param reading - The figure.
 * @returns The text shown beside its name and read out with its bar.
 */
const meterText = (reading: VirtualServerMeterReading): string =>
  reading.limit === null ? reading.used : t('client.services.serverActions.usage.of', { used: reading.used, limit: reading.limit })

/**
 * Asks the reader to confirm an action.
 *
 * @param action - The action to confirm.
 */
const ask = (action: VirtualServerAction): void => {
  pending.value = action
}

/**
 * Runs the confirmed action and closes the confirmation. A refusal is shown in the card, not here.
 *
 * @returns Resolves when the attempt has ended.
 */
const confirmPending = async (): Promise<void> => {
  const action = pending.value
  if (action === VirtualServerAction.Stop) {
    await stop()
  } else if (action === VirtualServerAction.ForcePowerOff) {
    await forcePowerOff()
  } else if (action === VirtualServerAction.Reboot) {
    await reboot()
  } else if (action === VirtualServerAction.Rebuild && typeof selectedImage.value === 'string') {
    if (await rebuild(selectedImage.value) === ActionOutcome.Succeeded) {
      selectedImage.value = null
    }
  } else if (action === VirtualServerAction.ResetRootPassword) {
    await resetRootPassword()
  }
  pending.value = null
}

onMounted(async () => {
  await loadCapabilities()
  await Promise.all([loadUsage(), loadImages()])
})
</script>
