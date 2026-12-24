<template>
  <UiCommandPalette
    :model-value="modelValue"
    :commands="commands"
    :groups="groups"
    :title="$t('rdShell.search.title')"
    :placeholder="$t('rdShell.search.trigger')"
    :hint="$t('rdShell.search.hint')"
    :empty-text="(query: string) => loading ? $t('rdShell.search.loading') : $t('rdShell.search.empty', { query })"
    testid="client-command-palette"
    @update:model-value="emit('update:modelValue', $event)"
    @select="open"
  />
</template>

<script setup lang="ts">
/**
 * The client area's quick search (⌘K / Ctrl+K): the sections the person may open and a few common actions in the kit's
 * command palette. It searches what the menu already offers, so it never shows a link the person may not follow.
 */
import { CreditCard, Globe, LifeBuoy, ShoppingCart } from 'lucide-vue-next'
import { CLIENT_CREDIT_ADD_PATH, CLIENT_TICKET_NEW_PATH } from '~/constants/clientRoutes'
import { SITE_DOMAINS_PATH, SITE_HOSTING_PATH } from '~/constants/siteRoutes'
import { useClientStore } from '~/stores/client'
import { RECORD_GROUPS, buildRecordCommands } from '~/components/client/layout/palette/recordCommands'
import type { ClientNavItem } from '~/types/clientnavitem'
import type { UiCommand, UiCommandGroup } from '~/components/ui/UiCommandPalette.vue'

/** A palette entry with where it leads. */
interface ClientCommand extends UiCommand {
  /** Where it leads, without the language prefix. */
  to: string
}

/** Props of ClientLayoutCommandPalette. */
interface Props {
  /** Whether the palette is open (v-model). */
  modelValue: boolean
  /** The sections the person may open, as the menu shows them. */
  items: ClientNavItem[]
}

/** Props of the palette. */
const props = defineProps<Props>()

/** Events of ClientLayoutCommandPalette. */
const emit = defineEmits<{
  /** Opens or closes the palette. */
  'update:modelValue': [value: boolean]
}>()

/** Translator for the labels. */
const { t } = useI18n()

/** Prefixes a path with the reader's language. */
const localePath = useLocalePath()

/** Client store: the records the palette searches. */
const store = useClientStore()

/** Whether every record list was loaded; stays false after a failed load so the next open retries. */
const loaded = ref(false)

/** Whether the records are being requested now. */
const loading = ref(false)

/** Loads the records the first time the palette opens; each action skips what the person may not see. */
watch(() => props.modelValue, (open) => {
  if (open && !loaded.value && !loading.value) {
    loading.value = true
    void Promise.allSettled([store.fetchServices(), store.fetchDomains(), store.fetchInvoices(), store.fetchTickets()]).then((results) => {
      loaded.value = results.every(result => result.status === 'fulfilled')
      loading.value = false
    })
  }
}, { immediate: true })

/** The lists: pages, actions, then the records. */
const groups = computed<UiCommandGroup[]>(() => [
  { key: 'pages', title: t('rdShell.search.pages') },
  { key: RECORD_GROUPS.services, title: t('client.nav.services') },
  { key: RECORD_GROUPS.domains, title: t('client.nav.domains') },
  { key: RECORD_GROUPS.invoices, title: t('client.nav.invoices') },
  { key: RECORD_GROUPS.tickets, title: t('client.nav.support') },
  { key: 'actions', title: t('rdShell.search.actions') },
])

/** The records of the sections the person may see. */
const records = computed(() => buildRecordCommands({
  services: store.services,
  domains: store.domains,
  invoices: store.invoices,
  tickets: store.tickets,
  mayDo: flag => store.mayDo(flag),
  names: { invoice: t('client.nav.invoices') },
}))

/** Every entry: the permitted sections, then the common actions. */
const commands = computed<ClientCommand[]>(() => [
  ...props.items.map(item => ({ key: `page${item.to.replace(/\//g, '-')}`, label: item.label, icon: item.icon, to: item.to, group: 'pages' })),
  { key: 'order-hosting', label: t('rdShell.dashboard.quick.orderHosting'), icon: ShoppingCart, to: SITE_HOSTING_PATH, group: 'actions' },
  { key: 'register-domain', label: t('rdShell.dashboard.quick.registerDomain'), icon: Globe, to: SITE_DOMAINS_PATH, group: 'actions' },
  { key: 'new-ticket', label: t('rdShell.dashboard.quick.newTicket'), icon: LifeBuoy, to: CLIENT_TICKET_NEW_PATH, group: 'actions' },
  { key: 'add-funds', label: t('rdShell.dashboard.quick.addFunds'), icon: CreditCard, to: CLIENT_CREDIT_ADD_PATH, group: 'actions' },
  ...records.value,
])

/**
 * Follows the chosen entry.
 *
 * @param command - The chosen entry.
 * @returns Nothing.
 */
const open = (command: UiCommand): void => {
  const target = commands.value.find(entry => entry.key === command.key)
  if (target) {
    navigateTo(localePath(target.to))
  }
}
</script>
