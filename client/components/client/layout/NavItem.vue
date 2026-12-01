<template>
  <NuxtLink
    :to="localePath(item.to)"
    class="group flex min-h-11 items-center gap-3 rounded-xl px-3 py-2.5 text-sm font-medium transition-all duration-200"
    :class="active
      ? 'border border-primary-500/20 bg-primary-500/10 text-text-accent'
      : 'text-text-secondary hover:bg-surface-hover hover:text-text-primary'"
    :data-testid="testid"
    @click="$emit('navigate')"
  >
    <component
      :is="item.icon"
      :size="18"
      :stroke-width="2"
      :class="active
        ? 'shrink-0 text-text-accent'
        : 'shrink-0 text-text-muted group-hover:text-text-secondary'"
    />
    <UiText :as="UiTextTag.Span" size="sm" tone="inherit" weight="medium" class="min-w-0 break-words">{{ item.label }}</UiText>
  </NuxtLink>
</template>

<script setup lang="ts">
/**
 * One link of the client sidebar: icon and label, highlighted when it is the current section.
 */
import type { ClientNavItem } from '~/types/clientnavitem'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of ClientLayoutNavItem. */
interface Props {
  /** The link to render. */
  item: ClientNavItem
  /** Whether the current route is inside this link's section. */
  active: boolean
}

/** Props of the component with their defaults applied. */
const props = defineProps<Props>()

/** Events of ClientLayoutNavItem. */
defineEmits<{
  /** The link was followed, so a mobile drawer can close. */
  navigate: []
}>()

/** Prefixes a path with the reader's language, so following the link keeps it. */
const localePath = useLocalePath()

/** `data-testid` derived from the target: `/client/domains` becomes `nav-client-domains`. */
const testid = computed(() => `nav-${props.item.to.replace(/^\//, '').replace(/\//g, '-')}`)
</script>
