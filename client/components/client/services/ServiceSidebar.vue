<template>
  <UiBlock class="flex flex-col gap-3" data-testid="service-sidebar">
    <UiBlock class="min-w-0">
      <UiBlock role="tablist" :aria-label="$t('client.services.sectionManage')" class="flex flex-wrap items-center gap-1 border-b border-rd-line">
        <UiButton
          v-for="(tab, index) in tabs"
          :key="tab.key"
          :ref="(el) => setTabRef(el, index)"
          variant="bare"
          role="tab"
          :aria-selected="activeTab === tab.key"
          :tabindex="activeTab === tab.key || (!hasActive && index === 0) ? 0 : -1"
          :data-testid="`service-tab-${tab.key}`"
          :class="tabClasses(tab)"
          @click="emit('update:activeTab', tab.key)"
          @keydown="onKeydown($event, index)"
        >
          <component :is="tab.icon" :size="15" :stroke-width="2" :class="tab.plugin ? 'text-rd-accent' : ''" aria-hidden="true" />
          <UiBlock as="span">{{ tab.label }}</UiBlock>
          <!-- The word is drawn by CSS from the attribute, so the tab's name stays exactly the plugin's label. -->
          <UiBlock
v-if="tab.plugin"
            as="span"
            class="plugin-badge ml-0.5 rounded-pill bg-gradient-brand px-1.5 py-px text-[11px] font-semibold uppercase leading-4 tracking-wide text-on-brand"
            :data-label="$t('rdService.tabs.new')"
            data-testid="service-tab-plugin-badge"
            aria-hidden="true"
          />
          <UiBlock v-if="activeTab === tab.key" as="span" class="tab-ink absolute inset-x-2 -bottom-px h-0.5 rounded-full bg-gradient-brand" aria-hidden="true" />
        </UiButton>
      </UiBlock>
    </UiBlock>

    <UiBlock v-if="hasLinks" class="flex flex-wrap items-center gap-2" data-testid="service-actions">
      <UiButton
        v-if="canSignIn"
        variant="bare"
        :loading="ssoLoading"
        :class="CHIP_CLASSES"
        data-testid="service-link-panel"
        @click="emit('panel')"
      >
        <ClientServicesServicePanelIcon v-if="!ssoLoading" :service="service" :fallback="Monitor" :size="15" />
        {{ $t('client.services.actionOpenPanel') }}
      </UiButton>
      <UiButton
        v-if="webmailUrl"
        variant="bare"
        :href="webmailUrl"
        target="_blank"
        rel="noopener noreferrer"
        :class="CHIP_CLASSES"
        data-testid="service-link-webmail"
      >
        <Mail :size="15" :stroke-width="2" />
        {{ $t('client.services.linkWebmail') }}
      </UiButton>
      <UiButton v-if="canTicket" variant="bare" :to="CLIENT_TICKET_NEW_PATH" :class="CHIP_CLASSES" data-testid="service-open-ticket">
        <MessageSquare :size="15" :stroke-width="2" />
        {{ $t('client.services.actionOpenTicket') }}
      </UiButton>
      <UiButton
        v-if="canSetUp"
        variant="bare"
        :to="clientServiceSetupPath(serviceId)"
        :class="[CHIP_CLASSES, '!border-rd-warn/40 !text-rd-warn']"
        data-testid="service-nav-setup"
      >
        <Zap :size="15" :stroke-width="2" />
        {{ $t('client.services.completeSetup') }}
      </UiButton>
    </UiBlock>

    <!-- The panel refused the sign-in: the API's own sentence is shown and nothing is opened. -->
    <UiText v-if="ssoError" size="xs" tone="danger" data-testid="service-sso-error">{{ ssoError }}</UiText>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ServiceSidebar. The navigation of the service detail page, drawn as a row of tabs under the hero (the name stays for
 * the page and its tests): the panels to switch between with a gradient ink under the open one, then the tabs plugins
 * add, which look like the host's own but carry a sparkle, a gradient "new" badge and a soft glow so a reader notices
 * them. Beside the tabs sit chips for the actions (open a ticket, finish setup) and, while the account is live, the
 * control panel and webmail. A real tab list: one tab stop, arrow / Home / End keys move the choice.
 */
import { computed, ref } from 'vue'
import type { ComponentPublicInstance, Component } from 'vue'
import { ArrowUpDown, KeyRound, LayoutGrid, Mail, MessageSquare, Monitor, Sparkles, Terminal, XCircle, Zap } from 'lucide-vue-next'
import { CLIENT_TICKET_NEW_PATH, clientServiceSetupPath } from '~/constants/clientRoutes'
import { Permission } from '~/types/permission'
import { useClientStore } from '~/stores/client'
import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'
import type { PluginServiceTab } from '~/types/pluginservicetab'
import { ServiceTab } from '~/types/servicetab'
import { canSignInToControlPanel, hasLiveHostingAccount, webmailUrl as buildWebmailUrl } from '~/utils/controlPanel'
import { serviceAwaitsSetup } from '~/utils/serviceSetup'

/** One tab of the row. */
interface TabEntry {
  /** The key the page switches on: a `ServiceTab` value or a plugin tab's key. */
  key: string
  /** The visible label. */
  label: string
  /** Lucide icon of the tab. */
  icon: Component
  /** Whether a plugin added the tab. */
  plugin?: boolean
}

/** Translates a key into the active locale. */
const { t } = useI18n()

/** Props of ServiceSidebar. */
interface Props {
  /** The service being shown. */
  service: ClientService
  /** The id of the service, for the setup link. */
  serviceId: string
  /** The panel currently shown, a `ServiceTab` value or a plugin tab's key. */
  activeTab: string
  /** Whether the control-panel sign-in is in flight. */
  ssoLoading: boolean
  /** The sentence for a failed automatic sign-in; empty when there is none. */
  ssoError: string
  /** The tabs plugins add, after the host's own panels. */
  pluginTabs?: PluginServiceTab[]
}

/** The props, read by the webmail address. */
const props = withDefaults(defineProps<Props>(), {
  pluginTabs: () => [],
})

/** Events the component raises. */
const emit = defineEmits<{
  /** The reader picked another panel: a `ServiceTab` value or a plugin tab's key. */
  'update:activeTab': [value: string]
  /** The reader asked to sign in to the control panel. */
  panel: []
}>()

/** Frame of one action chip. */
const CHIP_CLASSES = 'inline-flex items-center gap-2 rounded-pill border border-rd-line bg-rd-surface px-3 py-1.5 text-xs font-semibold text-rd-muted transition duration-fast hover:-translate-y-px hover:border-rd-line-strong hover:text-rd-text'

/** The client store, which knows what the signed-in person may do. */
const store = useClientStore()

/** Rendered tab elements, by index, for moving focus with the keyboard. */
const tabRefs = ref<HTMLElement[]>([])

/** Whether the person may open a support ticket. */
const canTicket = computed(() => store.mayDo(Permission.ViewOpenSupportTickets))

/** Whether the person may complete an order's setup, and cancel a service: both place orders. */
const canOrder = computed(() => store.mayDo(Permission.PlaceNewOrders))

/** Whether the setup action is offered: a pending hosting service (a digital one has none) the person may order for. */
const canSetUp = computed(() => serviceAwaitsSetup(props.service) && canOrder.value)

/** Whether the service still has a hosting account: a terminated one has none, so nothing that reaches the panel is offered. */
const liveAccount = computed(() => hasLiveHostingAccount(props.service))

/** Whether the person may sign in to the control panel from here. */
const canSignIn = computed(() => Boolean(props.service.server) && liveAccount.value && canSignInToControlPanel(props.service, store.mayDo(Permission.AllowSingleSignOn)))

/** Whether the person may change the service's control-panel password, on a service whose account is still there. */
const canChangePassword = computed(() => liveAccount.value && store.mayDo(Permission.ViewModifyPasswords))

/** Address of the service's webmail, on its own server; undefined without a server or a live account (the chip is hidden then). */
const webmailUrl = computed(() => (props.service.server && liveAccount.value ? buildWebmailUrl(props.service.server.hostname) : undefined))

/** Whether any action chip shows. */
const hasLinks = computed(() => canSignIn.value || Boolean(webmailUrl.value) || canTicket.value || canSetUp.value)

/** The panels the row switches between, the host's own first, then the plugins'. */
const tabs = computed<TabEntry[]>(() => [
  { key: ServiceTab.Overview, label: t('client.services.tabOverview'), icon: LayoutGrid },
  ...(canChangePassword.value
    ? [{ key: ServiceTab.Password, label: t('client.services.tabChangePassword'), icon: KeyRound }]
    : []),
  // SSH keys are login credentials, so they sit behind the same permission as the password.
  ...(canChangePassword.value
    ? [{ key: ServiceTab.Ssh, label: t('client.services.tabSsh'), icon: Terminal }]
    : []),
  // The backend refuses a plan change on a service that is not active.
  // A service that ends at its period end cannot change plan or be cancelled again; the notices say why and offer the withdrawal.
  ...(canOrder.value && props.service.status === ServiceStatus.Active && !props.service.endsAtPeriodEnd
    ? [{ key: ServiceTab.PlanChange, label: t('client.services.tabPlanChange'), icon: ArrowUpDown }]
    : []),
  // Nor can one that has already ended.
  ...(canOrder.value && liveAccount.value && !props.service.endsAtPeriodEnd ? [{ key: ServiceTab.Cancel, label: t('client.services.cancelBtn'), icon: XCircle }] : []),
  ...props.pluginTabs.map(tab => ({ ...tab, icon: Sparkles, plugin: true })),
])

/** Whether the open panel is one of the tabs. */
const hasActive = computed(() => tabs.value.some(tab => tab.key === props.activeTab))

/**
 * Class list of one tab: the open one is strong and inked, a plugin tab glows softly.
 *
 * @param tab - The tab.
 * @returns The classes.
 */
const tabClasses = (tab: TabEntry): string => {
  const active = props.activeTab === tab.key
  return [
    'relative shrink-0 gap-2 !whitespace-nowrap !rounded-b-none !rounded-t-control px-3.5 py-2.5 text-sm transition-colors duration-fast',
    active ? 'font-medium text-rd-text' : 'text-rd-muted hover:bg-rd-surface-2 hover:text-rd-text',
    tab.plugin ? 'plugin-tab' : '',
  ].filter(Boolean).join(' ')
}

/**
 * Stores a tab element so the keyboard can focus it.
 *
 * @param el - The rendered element, or null when it unmounts.
 * @param index - Position of the tab.
 */
const setTabRef = (el: Element | ComponentPublicInstance | null, index: number): void => {
  // The tab is a kit button, so the ref is its component; its root element is the button that takes focus.
  const node = el && !(el instanceof Element) ? (el.$el as Element | null) : el
  if (node instanceof HTMLElement) {
    tabRefs.value[index] = node
  }
}

/**
 * Moves the choice with the arrow, Home and End keys, wrapping at both ends, and follows it with focus.
 *
 * @param event - The key event.
 * @param index - Position of the tab that has focus.
 */
const onKeydown = (event: KeyboardEvent, index: number): void => {
  const count = tabs.value.length
  let target: number
  if (event.key === 'ArrowRight') {
    target = (index + 1) % count
  } else if (event.key === 'ArrowLeft') {
    target = (index - 1 + count) % count
  } else if (event.key === 'Home') {
    target = 0
  } else if (event.key === 'End') {
    target = count - 1
  } else {
    return
  }
  event.preventDefault()
  const tab = tabs.value[target]
  if (tab) {
    emit('update:activeTab', tab.key)
    tabRefs.value[target]?.focus()
  }
}
</script>

<style scoped>
.tab-ink {
  transform-origin: center;
  animation: tab-ink 0.35s cubic-bezier(0.2, 0.8, 0.2, 1);
}

.plugin-tab {
  background-image: linear-gradient(180deg, color-mix(in srgb, var(--rd-grad-to) 10%, transparent), transparent 85%);
}

.plugin-tab::before {
  content: '';
  position: absolute;
  inset: 4px 2px 0;
  z-index: -1;
  border-radius: inherit;
  box-shadow: 0 0 18px color-mix(in srgb, var(--rd-grad-to) 35%, transparent);
  opacity: 0.6;
  animation: plugin-glow 2.6s ease-in-out infinite;
}

.plugin-badge::before {
  content: attr(data-label);
}

.plugin-badge {
  box-shadow: 0 0 10px color-mix(in srgb, var(--rd-grad-to) 55%, transparent);
}

@keyframes tab-ink {
  from {
    transform: scaleX(0);
    opacity: 0;
  }
}

@keyframes plugin-glow {
  0%,
  100% {
    opacity: 0.25;
  }

  50% {
    opacity: 0.9;
  }
}

@media (prefers-reduced-motion: reduce) {
  .tab-ink,
  .plugin-tab::before {
    animation: none;
  }
}
</style>
