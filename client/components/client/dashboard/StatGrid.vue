<template>
  <UiGrid ref="grid" cols="4" gap="md" class="max-[359px]:grid-cols-1" data-testid="dashboard-stats">
    <NuxtLink
      v-for="stat in stats"
      :key="stat.key"
      :to="stat.to"
      :class="tileLinkClasses"
      :data-testid="`dashboard-stat-${stat.key}`"
      @pointermove="spotlight"
    >
      <!-- On a phone the label has the full width and the icon sits beside the number, so a long word is not split. -->
      <UiBlock
        as="span"
        class="min-w-0 hyphens-auto break-words text-[11px] font-semibold uppercase leading-4 tracking-normal text-rd-faint max-sm:col-span-2 sm:text-xs sm:tracking-[0.06em]"
        :data-testid="`dashboard-stat-label-${stat.key}`"
      >{{ stat.label }}</UiBlock>
      <UiBlock
        as="span"
        class="col-start-2 grid h-10 w-10 place-items-center rounded-[10px] transition-transform duration-300 ease-out group-hover:-rotate-6 group-hover:scale-110 max-sm:row-start-2 sm:h-11 sm:w-11"
        :class="ICON_TONE_CLASSES[stat.tone]"
        aria-hidden="true"
      >
        <component :is="stat.icon" :size="18" :stroke-width="1.9" />
      </UiBlock>
      <UiSkeleton v-if="loading" shape="block" class="col-start-1 row-start-2 h-8 !w-16 self-center" />
      <UiText
        :as="UiTextTag.P"
        size="inherit"
        tone="inherit"
        weight="bold"
        class="col-start-1 row-start-2 self-center font-display text-[32px] leading-none tracking-tight tabular-nums text-rd-text"
        :class="loading ? 'sr-only' : ''"
        data-testid="ui-stat-tile-value"
      >{{ loading ? '—' : shown(stat) }}</UiText>
      <UiText
        :as="UiTextTag.P"
        size="xs"
        tone="inherit"
        :weight="stat.hint ? 'medium' : 'normal'"
        class="col-span-2 flex min-h-[18px] items-center gap-1.5"
        :class="stat.hint ? 'text-rd-warn' : 'text-rd-faint'"
      >
        <UiBlock v-if="stat.hint" as="span" class="rd-live-dot !h-1.5 !w-1.5" aria-hidden="true" />
        {{ stat.hint ?? '' }}
      </UiText>
    </NuxtLink>
  </UiGrid>
</template>

<script setup lang="ts">
/**
 * The counters at the top of the dashboard (active services, domains, unpaid invoices
 * and open tickets) each a tile that opens the matching section.
 *
 * Each number counts up from zero the first time the grid comes into view, and from its old value when it changes later.
 * The markup always carries the final number: the count only starts once the browser reports the grid on screen, so the
 * server render, a browser without an intersection observer, a reader who asked for less motion and the unit tests all
 * see the real figure at once. A tile lifts a little when hovered, a soft spotlight follows the pointer and its icon tilts.
 * While loading, a shimmering placeholder stands in for the number (the dash stays for screen readers).
 */
import { FileText, Globe, MessageSquare, Server } from 'lucide-vue-next'
import type { Component, ComponentPublicInstance } from 'vue'
import { CLIENT_DOMAINS_PATH, CLIENT_INVOICES_PATH, CLIENT_SERVICES_PATH, CLIENT_TICKETS_PATH } from '~/constants/clientRoutes'
import { Permission } from '~/types/permission'
import { useClientStore } from '~/stores/client'
import { DashboardStat } from '~/types/dashboardstat'
import { UiTextTag, UiTone } from '~/utils/ui/enums'
import { FOCUS_RING, ICON_TONE_CLASSES } from '~/utils/ui/tones'

/** What one tile shows. */
interface StatTile {
  /** Which counter this is. */
  key: DashboardStat
  /** Translated caption. */
  label: string
  /** The count. */
  value: number
  /** Lucide icon component. */
  icon: Component
  /** Tone of the icon. */
  tone: UiTone
  /** Line under the count, when the counter needs attention. */
  hint?: string
  /** Section the tile opens. */
  to: string
  /** Permission the person needs to see the tile, since the section behind it is theirs only then. */
  permission: Permission
}

/** Props of ClientDashboardStatGrid. */
const props = defineProps<{
  /** True while any section the counters read is still loading. */
  loading: boolean
}>()

/** How long one count runs, in milliseconds. */
const COUNT_DURATION_MS = 900

/** The media query of a reader who asked for less motion. */
const REDUCED_MOTION_QUERY = '(prefers-reduced-motion: reduce)'

/** Translator for the strings this file builds itself. */
const { t } = useI18n()
/** Client store: the signed-in person and their services, invoices, domains and tickets. */
const store = useClientStore()

/** The grid component, observed to start the count when it comes into view. */
const grid = ref<ComponentPublicInstance | null>(null)

/** The tiles the person may see, in display order: one per section they hold the permission for. */
const stats = computed<StatTile[]>(() => [
  {
    key: DashboardStat.Services,
    label: t('client.dashboard.statActiveServices'),
    value: store.activeServiceCount,
    icon: Server,
    tone: UiTone.Info,
    to: CLIENT_SERVICES_PATH,
    permission: Permission.ViewProductsServices
  },
  {
    key: DashboardStat.Domains,
    label: t('client.dashboard.statDomains'),
    value: store.domains.length,
    icon: Globe,
    tone: UiTone.Primary,
    to: CLIENT_DOMAINS_PATH,
    permission: Permission.ViewDomains
  },
  {
    key: DashboardStat.Invoices,
    label: t('client.dashboard.statUnpaidInvoices'),
    value: store.unpaidCount,
    icon: FileText,
    tone: store.unpaidCount > 0 ? UiTone.Warning : UiTone.Default,
    hint: store.unpaidCount > 0 ? t('client.dashboard.statActionRequired') : undefined,
    to: CLIENT_INVOICES_PATH,
    permission: Permission.ViewPayInvoices
  },
  {
    key: DashboardStat.Tickets,
    label: t('client.dashboard.statOpenTickets'),
    value: store.openTicketCount,
    icon: MessageSquare,
    tone: UiTone.Secondary,
    to: CLIENT_TICKETS_PATH,
    permission: Permission.ViewOpenSupportTickets
  }
].filter(stat => store.mayDo(stat.permission)))

/** The final number of every tile by its key, the value the count runs towards. */
const targets = computed<Partial<Record<DashboardStat, number>>>(() =>
  Object.fromEntries(stats.value.map(stat => [stat.key, stat.value])))

/** Class list of a tile's link: the redesign card, the lift and the pointer spotlight on hover, and the focus ring. */
const tileLinkClasses = [
  'rd-card rd-lift rd-spot group grid h-full grid-cols-[minmax(0,1fr)_auto] grid-rows-[1fr_auto_auto] gap-3 p-3 sm:p-5',
  FOCUS_RING,
].join(' ')

/**
 * Moves the hover spotlight of a tile to the pointer.
 *
 * @param event - The pointer move over the tile.
 * @returns Nothing.
 */
const spotlight = (event: PointerEvent): void => {
  const tile = event.currentTarget as HTMLElement
  const box = tile.getBoundingClientRect()
  tile.style.setProperty('--rd-mx', `${event.clientX - box.left}px`)
  tile.style.setProperty('--rd-my', `${event.clientY - box.top}px`)
}

/**
 * Counts numbers up to their targets on animation frames, once started; before that, and whenever motion is off, it
 * answers the targets themselves.
 *
 * @param source - The target numbers by key.
 * @returns `current`, the number to show per key while a count runs (empty otherwise), `start`, which begins counting
 * from zero, and `stop`, which ends any running count.
 */
const useCountUp = (source: () => Partial<Record<DashboardStat, number>>) => {
  /** The numbers drawn mid-count, by key; a key without one shows its target. */
  const current = ref<Partial<Record<DashboardStat, number>>>({})
  /** Whether the count has been started, after which later changes count from the old value too. */
  let started = false
  /** The pending animation frame, or 0. */
  let frame = 0

  /**
   * Ends a running count where it is, leaving the targets on screen.
   *
   * @returns Nothing.
   */
  const stop = (): void => {
    if (frame) {
      cancelAnimationFrame(frame)
      frame = 0
    }
    current.value = {}
  }

  /**
   * Runs one count from the given numbers to the current targets.
   *
   * @param from - The number each key starts at.
   * @returns Nothing.
   */
  const run = (from: Partial<Record<DashboardStat, number>>): void => {
    stop()
    const to = source()
    const began = performance.now()
    /**
     * Draws one frame of the count, easing out towards the end.
     *
     * @param now - The frame's time stamp.
     * @returns Nothing.
     */
    const step = (now: number): void => {
      const progress = Math.min(1, (now - began) / COUNT_DURATION_MS)
      const eased = 1 - Math.pow(1 - progress, 3)
      current.value = Object.fromEntries(Object.entries(to).map(([key, target]) => {
        const origin = from[key as DashboardStat] ?? 0
        return [key, Math.round(origin + ((target ?? 0) - origin) * eased)]
      }))
      if (progress < 1) {
        frame = requestAnimationFrame(step)
      } else {
        frame = 0
        current.value = {}
      }
    }
    frame = requestAnimationFrame(step)
  }

  /**
   * Starts the first count, from zero, unless the reader asked for less motion.
   *
   * @returns Nothing.
   */
  const start = (): void => {
    if (started || window.matchMedia?.(REDUCED_MOTION_QUERY).matches) {
      return
    }
    started = true
    run({})
  }

  watch(source, (next, previous) => {
    if (started && !window.matchMedia?.(REDUCED_MOTION_QUERY).matches) {
      run(previous)
    }
  })

  return { current, start, stop }
}

/** The running count of every tile. */
const counter = useCountUp(() => targets.value)

/**
 * The number a tile shows: the running count while one runs, its final value otherwise.
 *
 * @param stat - The tile.
 * @returns The number as text.
 */
const shown = (stat: StatTile): string => String(counter.current.value[stat.key] ?? stat.value)

/** Watches the grid come into view; null where the browser has no observer. */
let observer: IntersectionObserver | null = null

/** Whether the grid has been seen on screen, so the count can start once the data is in. */
const seen = ref(false)

onMounted(() => {
  const element = grid.value?.$el as Element | undefined
  if (!element || typeof IntersectionObserver === 'undefined') {
    return
  }
  observer = new IntersectionObserver((entries) => {
    if (entries.some(entry => entry.isIntersecting)) {
      seen.value = true
      observer?.disconnect()
      observer = null
    }
  })
  observer.observe(element)
})

onUnmounted(() => {
  observer?.disconnect()
  observer = null
  counter.stop()
})

// Counting while the numbers are still dashes would only count to zero: the count starts once the grid was seen and
// the data is in, whichever comes last.
watch([seen, () => props.loading], ([isSeen, isLoading]) => {
  if (isSeen && !isLoading) {
    counter.start()
  }
})
</script>
