<template>
  <UiBlock as="section" class="flex flex-col gap-4" data-testid="service-quick-actions">
    <UiBlock class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
      <UiHeading :level="2" size="bare" class="font-display text-xl font-bold tracking-tight text-rd-text">{{ $t('rdService.tools.title') }}</UiHeading>
      <UiText size="sm" tone="subtle">{{ $t('rdService.tools.subtitle') }}</UiText>
    </UiBlock>
    <UiBlock class="grid grid-cols-1 gap-3 sm:grid-cols-2 md:grid-cols-3 xl:grid-cols-4">
      <UiButton
        v-if="canSignIn"
        variant="bare"
        :loading="ssoLoading"
        :class="[TOOL_CLASSES, delay(0)]"
        data-testid="service-quick-panel"
        @click="emit('panel')"
      >
        <UiBlock as="span" :class="TILE_CLASSES">
          <ClientServicesServicePanelIcon v-if="!ssoLoading" :service="service" :fallback="Monitor" :size="18" />
        </UiBlock>
        <UiBlock as="span" :class="TITLE_CLASSES">{{ $t('client.services.actionOpenPanel') }}</UiBlock>
        <UiBlock as="span" :class="HINT_CLASSES">{{ $t('rdService.tools.panelHint') }}</UiBlock>
      </UiButton>
      <UiButton
        v-for="(tool, index) in tools"
        :key="tool.key"
        variant="bare"
        :to="tool.to"
        :href="tool.href"
        :target="tool.href ? '_blank' : undefined"
        :rel="tool.href ? 'noopener noreferrer' : undefined"
        :class="[TOOL_CLASSES, delay(index + 1), tool.danger ? 'hover:!border-rd-bad/40' : '']"
        :data-testid="`service-quick-${tool.key}`"
        @click="tool.onClick?.()"
      >
        <UiBlock as="span" :class="[TILE_CLASSES, tool.danger ? 'group-hover:!bg-rd-bad/12 group-hover:!text-rd-bad' : '']">
          <component :is="tool.icon" :size="18" :stroke-width="2" />
        </UiBlock>
        <UiBlock as="span" :class="TITLE_CLASSES">{{ tool.label }}</UiBlock>
        <UiBlock as="span" :class="HINT_CLASSES">{{ tool.hint }}</UiBlock>
      </UiButton>
    </UiBlock>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ServiceQuickActions. The tools of the service overview as a grid of tiles that rise in one after another and lift on
 * hover, the icon tile taking the brand tint: sign in to the control panel, open webmail, the password, SSH keys and
 * plan panels, the domain's DNS, the related invoices, a support ticket and a cancellation. Each tile is shown only when
 * the service and the person allow it, and says in a line what it is for.
 */
import { computed } from 'vue'
import type { Component } from 'vue'
import { ArrowUpDown, Globe, KeyRound, LifeBuoy, Mail, Monitor, Receipt, Terminal, XCircle } from 'lucide-vue-next'
import { CLIENT_DOMAINS_PATH, CLIENT_TICKET_NEW_PATH } from '~/constants/clientRoutes'
import { Permission } from '~/types/permission'
import { useClientStore } from '~/stores/client'
import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'
import { ServiceTab } from '~/types/servicetab'
import { canSignInToControlPanel, hasLiveHostingAccount, webmailUrl as buildWebmailUrl } from '~/utils/controlPanel'

/** One tool tile. */
interface Tool {
  /** Stable key, also the suffix of its `data-testid`. */
  key: string
  /** Lucide icon of the tile. */
  icon: Component
  /** Name of the tool. */
  label: string
  /** One line on what it is for. */
  hint: string
  /** Internal route the tile opens. */
  to?: string
  /** External address the tile opens in a new tab. */
  href?: string
  /** What a click does when the tile is not a link. */
  onClick?: () => void
  /** Whether the tool undoes something (a cancellation), which tints it red on hover. */
  danger?: boolean
}

/** The frame of one tool tile: a surface that rises in, lifts and gains a shadow on hover. */
const TOOL_CLASSES = [
  'group flex h-full w-full flex-col !items-start !justify-start gap-2.5 rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface p-4 text-left text-rd-text shadow-[var(--rd-shadow-1)] animate-rise',
  'transition duration-base ease-out hover:-translate-y-0.5 hover:border-rd-line-strong hover:shadow-[var(--rd-shadow-2)]',
].join(' ')

/** The icon tile inside a tool: quiet at rest, brand-tinted and a little larger on hover. */
const TILE_CLASSES = 'grid h-10 w-10 place-items-center rounded-control bg-rd-surface-2 text-rd-muted transition duration-base ease-out group-hover:scale-105 group-hover:bg-rd-accent/15 group-hover:text-rd-accent'

/** The tool's name. */
const TITLE_CLASSES = 'text-sm font-semibold'

/** The tool's one-line hint. */
const HINT_CLASSES = 'text-xs font-normal text-rd-muted !whitespace-normal'

/** Entrance delays, written out so Tailwind emits them. */
const DELAYS: readonly string[] = [
  '[animation-delay:0ms]', '[animation-delay:50ms]', '[animation-delay:100ms]', '[animation-delay:150ms]', '[animation-delay:200ms]',
  '[animation-delay:250ms]', '[animation-delay:300ms]', '[animation-delay:350ms]', '[animation-delay:400ms]',
]

/** Translates a key into the active locale. */
const { t } = useI18n()

/** The client store, which knows what the signed-in person may do. */
const store = useClientStore()

/** Props of ServiceQuickActions. */
interface Props {
  /** The service the shortcuts act on; the panel sign-in needs it active and on a known server. */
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
  /** The reader asked to reload the related invoices. */
  invoices: []
  /** The reader asked to start a cancellation. */
  cancel: []
  /** The reader asked to open another panel of the page. */
  tab: [value: ServiceTab]
}>()

/** Whether the control-panel shortcut is offered: an active service on a known server, to a person allowed single sign-on. */
const canSignIn = computed(() => canSignInToControlPanel(props.service, store.mayDo(Permission.AllowSingleSignOn)))

/** Whether the service still has a hosting account. */
const liveAccount = computed(() => hasLiveHostingAccount(props.service))

/** Address of the service's webmail on its own server; undefined without a server or a live account, which hides the tile. */
const webmailUrl = computed(() => (props.service.server && liveAccount.value ? buildWebmailUrl(props.service.server.hostname) : undefined))

/** The tiles after the control panel, each when the service and the person allow it. */
const tools = computed<Tool[]>(() => {
  const list: Tool[] = []
  const mayPasswords = liveAccount.value && store.mayDo(Permission.ViewModifyPasswords)
  const mayOrder = store.mayDo(Permission.PlaceNewOrders)
  if (webmailUrl.value) {
    list.push({ key: 'webmail', icon: Mail, label: t('client.services.linkWebmail'), hint: t('rdService.tools.webmailHint'), href: webmailUrl.value })
  }
  if (mayPasswords) {
    list.push({ key: 'password', icon: KeyRound, label: t('client.services.tabChangePassword'), hint: t('rdService.tools.passwordHint'), onClick: () => emit('tab', ServiceTab.Password) })
    list.push({ key: 'ssh', icon: Terminal, label: t('client.services.tabSsh'), hint: t('rdService.tools.sshHint'), onClick: () => emit('tab', ServiceTab.Ssh) })
  }
  if (props.service.domain && store.mayDo(Permission.ViewDomains)) {
    list.push({ key: 'dns', icon: Globe, label: t('rdService.tools.dns'), hint: t('rdService.tools.dnsHint'), to: CLIENT_DOMAINS_PATH })
  }
  if (mayOrder && props.service.status === ServiceStatus.Active && !props.service.endsAtPeriodEnd) {
    list.push({ key: 'plan', icon: ArrowUpDown, label: t('client.services.tabPlanChange'), hint: t('rdService.tools.planHint'), onClick: () => emit('tab', ServiceTab.PlanChange) })
  }
  if (store.mayDo(Permission.ViewPayInvoices)) {
    list.push({ key: 'invoices', icon: Receipt, label: t('client.services.quickViewInvoices'), hint: t('rdService.tools.invoicesHint'), onClick: () => emit('invoices') })
  }
  if (store.mayDo(Permission.ViewOpenSupportTickets)) {
    list.push({ key: 'ticket', icon: LifeBuoy, label: t('client.services.actionOpenTicket'), hint: t('rdService.tools.ticketHint'), to: CLIENT_TICKET_NEW_PATH })
  }
  if (mayOrder && liveAccount.value && !props.service.endsAtPeriodEnd) {
    list.push({ key: 'cancel', icon: XCircle, label: t('client.services.cancelBtn'), hint: t('rdService.tools.cancelHint'), onClick: () => emit('cancel'), danger: true })
  }
  return list
})

/**
 * The entrance delay of a tile.
 *
 * @param index - Place of the tile.
 * @returns The delay class.
 */
const delay = (index: number): string => DELAYS[Math.min(DELAYS.length - 1, index)] ?? ''
</script>
