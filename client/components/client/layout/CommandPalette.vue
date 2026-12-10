<template>
  <UiCommandPalette
    :model-value="modelValue"
    :commands="commands"
    :groups="groups"
    :title="$t('rdShell.search.title')"
    :placeholder="$t('rdShell.search.placeholder')"
    :hint="$t('rdShell.search.hint')"
    :empty-text="(query: string) => $t('rdShell.search.empty', { query })"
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

/** The two lists: pages, then actions. */
const groups = computed<UiCommandGroup[]>(() => [
  { key: 'pages', title: t('rdShell.search.pages') },
  { key: 'actions', title: t('rdShell.search.actions') },
])

/** Every entry: the permitted sections, then the common actions. */
const commands = computed<ClientCommand[]>(() => [
  ...props.items.map(item => ({ key: `page${item.to.replace(/\//g, '-')}`, label: item.label, icon: item.icon, to: item.to, group: 'pages' })),
  { key: 'order-hosting', label: t('rdShell.dashboard.quick.orderHosting'), icon: ShoppingCart, to: SITE_HOSTING_PATH, group: 'actions' },
  { key: 'register-domain', label: t('rdShell.dashboard.quick.registerDomain'), icon: Globe, to: SITE_DOMAINS_PATH, group: 'actions' },
  { key: 'new-ticket', label: t('rdShell.dashboard.quick.newTicket'), icon: LifeBuoy, to: CLIENT_TICKET_NEW_PATH, group: 'actions' },
  { key: 'add-funds', label: t('rdShell.dashboard.quick.addFunds'), icon: CreditCard, to: CLIENT_CREDIT_ADD_PATH, group: 'actions' },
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
