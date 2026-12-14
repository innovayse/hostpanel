<template>
  <div role="status" :aria-label="$t('ui.loading')" :class="frameClasses" :data-testid="testid">
    <div v-for="row in rows" :key="row" :class="rowClasses">
      <span :class="[SHIMMER, 'h-10 w-10 shrink-0 rounded-[var(--rd-r)]']" />
      <span class="min-w-0 flex-1 space-y-2">
        <span :class="[SHIMMER, 'block h-3.5 w-2/5 rounded-[var(--rd-r-sm)]']" />
        <span :class="[SHIMMER, 'block h-3 w-1/4 rounded-[var(--rd-r-sm)]']" />
      </span>
      <span :class="[SHIMMER, 'hidden h-3.5 w-20 rounded-[var(--rd-r-sm)] sm:block']" />
      <span :class="[SHIMMER, 'h-6 w-20 shrink-0 rounded-full']" />
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiRowsSkeleton. The placeholder of a list while it is read: rows shaped like the real ones (a tile, two lines, a
 * figure and a status pill) with a light sheen sweeping across them. `cards` draws each row as its own card instead of
 * the rows of one framed table. The sheen is hidden when the reader asked for less motion.
 */

/** Props of UiRowsSkeleton. */
interface Props {
  /** How many placeholder rows. */
  rows?: number
  /** Separate cards instead of the rows of one frame. */
  cards?: boolean
  /** `data-testid` of the placeholder. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  rows: 5,
  cards: false,
  testid: 'client-rows-skeleton',
})

/** One placeholder shape: the track colour with a sheen sweeping over it. */
const SHIMMER = [
  'relative overflow-hidden bg-rd-surface-2',
  'after:absolute after:inset-0 after:-translate-x-full after:animate-sheen',
  'after:bg-gradient-to-r after:from-transparent after:via-surface-sheen after:to-transparent motion-reduce:after:hidden',
].join(' ')

/** Frame around the rows: one framed table, or a plain column of cards. */
const frameClasses = computed(() => (props.cards
  ? 'flex flex-col gap-3'
  : 'overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface shadow-[var(--rd-shadow-1)]'))

/** One row: a hairline between rows of a table, its own frame as a card. */
const rowClasses = computed(() => (props.cards
  ? 'flex items-center gap-4 rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface px-5 py-4 shadow-[var(--rd-shadow-1)]'
  : 'flex items-center gap-4 border-b border-rd-line px-5 py-4 last:border-b-0'))
</script>
