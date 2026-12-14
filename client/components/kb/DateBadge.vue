<template>
  <UiStack
    align="center"
    justify="center"
    gap="none"
    :class="['shrink-0 rounded-[var(--rd-r-lg)] border border-rd-accent/20 bg-rd-accent/10 text-rd-accent', large ? 'h-20 w-20' : 'h-16 w-16']"
    data-testid="support-date-badge"
  >
    <UiText :as="UiTextTag.Span" tone="inherit" weight="bold" :class="large ? 'text-2xl leading-none sm:text-3xl' : 'text-xl leading-none sm:text-2xl'">
      {{ day }}
    </UiText>
    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="mt-1 uppercase tracking-wider">
      {{ month }}
    </UiText>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * KbDateBadge: a calendar-leaf badge, the day large over the short month, in the reader's language. Used in front of
 * an announcement in the feed and on its page.
 */
import { UiTextTag } from '~/utils/ui/enums'

/** Props of KbDateBadge. */
interface Props {
  /** ISO timestamp to show. */
  date: string
  /** A larger leaf, for a page header. */
  large?: boolean
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  large: false,
})

/** The reader's language. */
const { locale } = useI18n()

/** The timestamp as a date, or null when it does not parse. */
const parsed = computed<Date | null>(() => {
  const value = new Date(props.date)
  return Number.isNaN(value.getTime()) ? null : value
})

/** Day of the month, two digits. */
const day = computed(() => (parsed.value ? new Intl.DateTimeFormat(locale.value, { day: '2-digit' }).format(parsed.value) : '—'))

/** Short month name, without a trailing dot. */
const month = computed(() => (parsed.value ? new Intl.DateTimeFormat(locale.value, { month: 'short' }).format(parsed.value).replace('.', '') : ''))
</script>
