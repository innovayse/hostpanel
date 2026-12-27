<template>
  <div class="w-full min-w-0 max-w-full">
    <div class="border-b border-rd-line">
      <nav ref="tablist" class="no-scrollbar -mb-px flex snap-x snap-proximity overflow-x-auto overscroll-x-contain" :class="[dense ? 'gap-5' : 'gap-6 sm:gap-8', fadeClass]" role="tablist" :aria-label="ariaLabel ?? $t('ui.tabs')">
        <button
          v-for="tab in tabs"
          :key="tab.value"
          type="button"
          role="tab"
          :aria-selected="modelValue === tab.value"
          :data-testid="`ui-tab-${tab.value}`"
          :class="getTabClasses(tab.value)"
          @click="selectTab(tab.value)"
        >
          <Icon v-if="tab.icon" :name="tab.icon" class="mr-2" />
          {{ tab.label }}
          <UiBadge v-if="tab.badge" :variant="modelValue === tab.value ? 'primary' : 'default'" size="sm" class="ml-2">
            {{ tab.badge }}
          </UiBadge>
        </button>
      </nav>
    </div>
    <div v-if="$slots.default" class="mt-6">
      <slot :active-tab="modelValue" />
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiTabs: a tab bar with an optional panel slot that receives the active tab value. The bar scrolls sideways when
 * the tabs do not fit the width, so none is cut off on a phone: the side that still hides tabs fades, and the active tab is
 * scrolled into view on first draw, when the selection changes and when the bar or a tab changes size.
 */

import { useScrollEdges } from '~/composables/useScrollEdges'

/** One tab. */
interface Tab {
  /** Value emitted and compared against `modelValue`. */
  value: string
  /** Text shown. */
  label: string
  /** Name of a leading icon (Nuxt Icon). */
  icon?: string
  /** Count or short text shown in a badge. */
  badge?: string | number
}

/** Props of UiTabs. */
interface Props {
  /** The tabs. */
  tabs: Tab[]
  /** Active tab value (v-model). */
  modelValue: string
  /** Accessible name of the tab list; defaults to the translated "Tabs". */
  ariaLabel?: string
  /** Draws a lower bar with closer tabs, for a narrow pane or a toolbar. */
  dense?: boolean
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  ariaLabel: undefined,
  dense: false,
})

/** The scrolling tab list, watched for the sides that hide tabs and searched for the active tab. */
const tablist = ref<HTMLElement | null>(null)

/**
 * Scrolls the active tab to the middle of the bar. Only the bar scrolls (`inline`), never the page (`block: 'nearest'`);
 * with no active tab nothing moves.
 */
const revealActive = (): void => {
  tablist.value?.querySelector<HTMLElement>('[role="tab"][aria-selected="true"]')?.scrollIntoView?.({ inline: 'center', block: 'nearest' })
}

/** The fade of the sides of the bar that hide tabs. */
const { fadeClass } = useScrollEdges(tablist, revealActive)

/** Brings the active tab into view on first draw. */
onMounted(revealActive)

/** Brings a newly active tab into view once its `aria-selected` is on the page. */
watch(() => props.modelValue, async () => {
  await nextTick()
  revealActive()
})

/** Emits the component raises. */
const emit = defineEmits<{
  /** The reader chose another tab. */
  'update:modelValue': [value: string]
}>()

/**
 * Emits the chosen tab.
 *
 * @param value Value of the clicked tab.
 */
const selectTab = (value: string): void => {
  emit('update:modelValue', value)
}

/**
 * Class list of a tab button.
 *
 * @param value Value of the tab.
 * @returns Active or idle classes.
 */
const getTabClasses = (value: string): string => {
  const base = 'ui-tab inline-flex shrink-0 snap-start items-center whitespace-nowrap border-b-2 px-1 text-sm font-medium transition-colors duration-200 ease-[var(--rd-ease)] rounded-t-[var(--rd-r-sm)] focus:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-rd-accent/40'
    + (props.dense ? ' py-3 sm:py-2.5' : ' py-4')
  return props.modelValue === value
    ? `${base} ui-tab-active border-rd-accent text-rd-accent`
    : `${base} border-transparent text-rd-muted hover:border-rd-line-strong hover:text-rd-text`
}
</script>
