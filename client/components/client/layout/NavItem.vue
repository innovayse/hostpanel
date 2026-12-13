<template>
  <NuxtLink
    :to="localePath(item.to)"
    class="group relative flex min-h-11 items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium transition-colors duration-200"
    :class="[
      active ? 'bg-primary-500/10 text-rd-accent-ink' : 'text-rd-muted hover:bg-rd-surface-2 hover:text-rd-text',
      collapsed ? 'lg:justify-center lg:px-0' : '',
      FOCUS_RING,
    ]"
    :title="collapsed ? item.label : undefined"
    :aria-current="active ? 'page' : undefined"
    :data-testid="testid"
    @click="$emit('navigate')"
  >
    <component
      :is="item.icon"
      :size="18"
      :stroke-width="1.9"
      class="shrink-0 transition-transform duration-300 ease-out group-hover:scale-110"
      :class="active ? 'text-rd-accent' : 'text-rd-faint group-hover:text-rd-text'"
      aria-hidden="true"
    />
    <UiText
      :as="UiTextTag.Span"
      size="sm"
      tone="inherit"
      weight="medium"
      class="min-w-0 flex-1 break-words"
      :class="collapsed ? 'lg:sr-only' : ''"
    >{{ item.label }}</UiText>
    <UiBlock
v-if="badge"
      as="span"
      class="shrink-0 rounded-full px-1.5 py-px font-mono text-[11px] font-semibold leading-4"
      :class="[badgeClass, collapsed ? 'lg:absolute lg:right-1.5 lg:top-1 lg:px-1 lg:text-[10px]' : '']"
      aria-hidden="true"
    >{{ badge.label }}</UiBlock>
  </NuxtLink>
</template>

<script lang="ts">
import type { ClientNavItem } from '~/types/clientnavitem'
import { UiTextTag } from '~/utils/ui/enums'
import { FOCUS_RING } from '~/utils/ui/tones'

/** A small count beside a sidebar link and how loud it is. */
export interface NavBadge {
  /** Text of the badge: a count or a short word. */
  label: string
  /** `warn` for something to act on, `new` for a brand-new section, `neutral` for a plain count. */
  tone: 'neutral' | 'warn' | 'new'
}
</script>

<script setup lang="ts">
/**
 * One link of the client sidebar: icon, label and an optional count badge, tinted when it is the current section.
 *
 * Collapsed (desktop only) it keeps the icon and the badge, moves the label to the accessibility tree and shows it as
 * the tooltip. The sidebar finds the active link by its `aria-current` to slide its gradient marker to it.
 */

/** Props of ClientLayoutNavItem. */
interface Props {
  /** The link to render. */
  item: ClientNavItem
  /** Whether the current route is inside this link's section. */
  active: boolean
  /** Whether the sidebar is collapsed to icons (desktop). */
  collapsed?: boolean
  /** Count or word shown after the label; none when omitted. */
  badge?: NavBadge | null
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  collapsed: false,
  badge: null,
})

/** Events of ClientLayoutNavItem. */
defineEmits<{
  /** The link was followed, so a mobile drawer can close. */
  navigate: []
}>()

/** Prefixes a path with the reader's language, so following the link keeps it. */
const localePath = useLocalePath()

/** `data-testid` derived from the target: `/client/domains` becomes `nav-client-domains`. */
const testid = computed(() => `nav-${props.item.to.replace(/^\//, '').replace(/\//g, '-')}`)

/** Colours of the badge per tone. */
const badgeClass = computed(() => {
  if (props.badge?.tone === 'warn') {
    return 'bg-tint-yellow text-status-yellow'
  }
  if (props.badge?.tone === 'new') {
    return 'bg-gradient-brand font-sans text-on-brand'
  }
  return 'bg-rd-surface-3 text-rd-muted'
})
</script>
