<template>
  <NuxtLink :to="clientTicketPath(ticket.id)" :data-testid="`ticket-row-${ticket.id}`" :class="frameClasses">
    <!-- The leading edge carries the ticket's state at a glance: blue while staff owe an answer, brand once they replied, grey when closed. -->
    <UiBlock as="span" :class="['absolute inset-y-0 left-0 w-[3px]', edgeClass]" aria-hidden="true" />
    <UiStack direction="row" justify="between" align="start" gap="md" class="max-sm:flex-col max-sm:gap-3">
      <UiStack direction="row" align="start" gap="sm" class="min-w-0">
        <UiTile
          :icon="MessageSquare"
          :tone="open ? 'primary' : 'default'"
          size="lg"
          class="transition-transform duration-base ease-spring group-hover:-rotate-6 group-hover:scale-110"
        />
        <UiStack gap="xs" class="min-w-0">
          <UiStack direction="row" align="start" gap="xs" class="min-w-0">
            <UiText :as="UiTextTag.Span" size="xs" tone="subtle" class="shrink-0 font-mono tabular-nums">#{{ ticket.id }}</UiText>
            <UiText :as="UiTextTag.H3" size="sm" weight="semibold" class="line-clamp-2 break-words sm:line-clamp-1 transition-colors group-hover:text-rd-accent">
              {{ ticket.subject }}
            </UiText>
          </UiStack>
          <UiStack direction="row" align="center" gap="sm" wrap>
            <UiText :as="UiTextTag.Span" size="xs" tone="subtle">{{ ticket.departmentName }}</UiText>
            <UiText :as="UiTextTag.Span" size="xs" tone="subtle">·</UiText>
            <UiText :as="UiTextTag.Span" size="xs" tone="subtle">{{ formatDateTime(ticket.createdAt) }}</UiText>
            <UiText v-if="ticket.lastReplyAt" :as="UiTextTag.Span" size="xs" tone="subtle">
              · {{ $t('client.tickets.lastReply') }} {{ formatDateTime(ticket.lastReplyAt) }}
            </UiText>
          </UiStack>
        </UiStack>
      </UiStack>
      <UiStack direction="row" align="center" gap="sm" class="flex-shrink-0 max-sm:pl-[3.25rem]">
        <UiBlock v-if="ticket.replyCount > 0" as="span" class="hidden items-center gap-1 text-xs text-rd-muted sm:inline-flex" data-testid="ticket-row-replies">
          <MessagesSquare :size="13" :stroke-width="2" aria-hidden="true" />
          <UiBlock as="span" class="tabular-nums">{{ ticket.replyCount }}</UiBlock>
        </UiBlock>
        <UiBadge :variant="priorityTone" size="sm" rounded class="hidden capitalize sm:inline-flex">{{ ticket.priority }}</UiBadge>
        <ClientStatusBadge :status="ticket.status" />
        <ChevronRight :size="16" :stroke-width="2" class="hidden text-rd-muted transition-transform duration-base group-hover:translate-x-1 sm:block" aria-hidden="true" />
      </UiStack>
    </UiStack>
  </NuxtLink>
</template>

<script setup lang="ts">
/**
 * TicketRow. One row of the ticket list: number, subject, department, dates, reply count, priority
 * and status, the whole row being a link to the ticket. The leading edge is tinted by the ticket's
 * state; the card lifts and its tile tilts a little under the pointer.
 */
import { clientTicketPath } from '~/constants/clientRoutes'
import { ChevronRight, MessageSquare, MessagesSquare } from 'lucide-vue-next'
import type { ClientTicket } from '~/types/clientticket'
import { TicketPriority } from '~/types/ticketpriority'
import { TicketStatus } from '~/types/ticketstatus'
import { formatDateTime } from '~/utils/formatDate'
import { isTicketOpen } from '~/utils/ticketOpen'
import { UiTextTag, UiTone } from '~/utils/ui/enums'
import { FOCUS_RING } from '~/utils/ui/tones'

/** Props of TicketRow. */
interface Props {
  /** The ticket the row shows. */
  ticket: ClientTicket
}

/** The props of the component. */
const props = defineProps<Props>()

/** Whether the ticket is still open. */
const open = computed(() => isTicketOpen(props.ticket))

/** Class list of the card: the kit surface, lifting on hover. */
const frameClasses = [
  'group relative block overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface p-4 pl-5 shadow-[var(--rd-shadow-1)] sm:p-5 sm:pl-6',
  'transition duration-base ease-out hover:-translate-y-0.5 hover:border-rd-accent/30 hover:shadow-[var(--rd-shadow-2)]',
  FOCUS_RING,
].join(' ')

/** Colour of the leading edge by state. */
const edgeClass = computed(() => {
  if (props.ticket.status === TicketStatus.Closed) {
    return 'bg-rd-line-strong'
  }
  if (props.ticket.status === TicketStatus.AwaitingReply) {
    return 'bg-gradient-brand'
  }
  return 'bg-rd-info'
})

/** Tone of the priority pill: high and urgent stand out, the rest stay quiet. */
const priorityTone = computed<UiTone>(() => {
  const priority = String(props.ticket.priority)
  if (priority === String(TicketPriority.High) || priority.toLowerCase() === 'urgent') {
    return UiTone.Danger
  }
  return priority === String(TicketPriority.Medium) ? UiTone.Warning : UiTone.Default
})
</script>
