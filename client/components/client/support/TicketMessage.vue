<template>
  <article :class="bubbleClasses" :data-side="staff ? 'staff' : 'own'" data-testid="ticket-message">
    <UiStack direction="row" align="center" justify="between" gap="sm" :class="['mb-2.5', !staff && 'flex-row-reverse']">
      <UiStack direction="row" align="center" gap="sm" :class="['min-w-0', !staff && 'flex-row-reverse text-right']">
        <UiBlock as="span" :class="['relative shrink-0 rounded-full', staff && 'ring-2 ring-rd-accent/40 ring-offset-2 ring-offset-rd-surface']">
          <UiAvatar :first-name="author" size="sm" />
        </UiBlock>
        <UiStack gap="none" class="min-w-0">
          <UiText :as="UiTextTag.Span" size="sm" weight="semibold" truncate>{{ author }}</UiText>
          <UiText :as="UiTextTag.Span" size="xs" tone="subtle">{{ date }}</UiText>
        </UiStack>
      </UiStack>
      <UiBadge v-if="badge" :variant="staff ? 'primary' : 'info'" size="sm" rounded class="shrink-0">{{ badge }}</UiBadge>
    </UiStack>
    <!-- Plain text with its line breaks kept; never rendered as markup. -->
    <UiText size="sm" class="break-words leading-relaxed whitespace-pre-wrap text-rd-text">{{ message }}</UiText>
  </article>
</template>

<script setup lang="ts">
/**
 * TicketMessage. One message of a support ticket thread, drawn as a chat bubble: the client's own
 * messages sit on the right on the brand-tinted glass, staff answers on the left with a ringed
 * avatar and a soft brand wash. Each bubble shows who wrote it, when, a badge naming the side
 * (you / staff) and the text with its line breaks kept. The bubble rises into place; the parent
 * column aligns it by its own `self-*` class.
 */
import { UiTextTag } from '~/utils/ui/enums'

/** Props of TicketMessage. */
interface Props {
  /** Display name of the author. */
  author: string
  /** When the message was posted, already formatted for display. */
  date: string
  /** The message body, shown as plain text. */
  message: string
  /** Short label naming the side the message came from. */
  badge?: string
  /** Whether a member of staff wrote it (left side, tinted bubble). */
  staff?: boolean
}

/** The props of the component. */
const props = withDefaults(defineProps<Props>(), {
  badge: undefined,
  staff: false,
})

/** Class list of the bubble: side, corner, surface and the entrance. */
const bubbleClasses = computed(() => [
  'w-full max-w-[85%] animate-rise rounded-[var(--rd-r-lg)] border p-4 shadow-[var(--rd-shadow-1)] transition-shadow duration-base hover:shadow-[var(--rd-shadow-2)] sm:p-5',
  props.staff
    ? 'self-start rounded-tl-md border-rd-accent/20 bg-rd-accent/5'
    : 'self-end rounded-tr-md border-rd-line bg-rd-surface',
])
</script>
