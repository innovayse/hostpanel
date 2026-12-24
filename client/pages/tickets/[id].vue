<template>
  <UiStack gap="lg">
    <UiBackLink :to="CLIENT_TICKETS_PATH" :label="$t('client.tickets.backTo')" testid="ticket-back" />

    <UiStack v-if="pending">
      <UiSkeleton shape="block" class="h-32 !rounded-[var(--rd-r-lg)]" />
      <UiSkeleton shape="block" class="h-28 w-3/4 self-end !rounded-[var(--rd-r-lg)]" />
      <UiSkeleton shape="block" class="h-28 w-3/4 !rounded-[var(--rd-r-lg)]" />
    </UiStack>

    <UiCard v-else-if="error || !ticket" class="animate-rise">
      <UiEmptyState :icon="AlertCircle" :title="$t('client.tickets.notFound')" :description="error || undefined">
        <UiButton :to="CLIENT_TICKETS_PATH" variant="subtle" data-testid="ticket-not-found-back">
          <ArrowLeft :size="16" :stroke-width="2" class="mr-2" />
          {{ $t('client.tickets.backTo') }}
        </UiButton>
      </UiEmptyState>
    </UiCard>

    <template v-else>
      <UiHeroFrame data-testid="ticket-header">
        <UiStack direction="row" justify="between" align="start" wrap gap="md">
          <UiStack direction="row" align="center" class="min-w-0">
            <UiTile :icon="MessageSquare" size="xl" class="rounded-[var(--rd-r-lg)] bg-gradient-brand text-on-brand shadow-glow-primary" />
            <UiStack gap="xs" class="min-w-0">
              <UiHeading :level="1" size="section" class="break-words font-display tracking-tight">{{ ticket.subject }}</UiHeading>
              <UiStack direction="row" align="center" gap="sm" wrap>
                <UiText :as="UiTextTag.Span" size="xs" tone="subtle" class="font-mono">#{{ ticket.id }}</UiText>
                <UiText :as="UiTextTag.Span" size="xs" tone="subtle">·</UiText>
                <UiText :as="UiTextTag.Span" size="xs" tone="subtle">{{ ticket.departmentName }}</UiText>
                <UiText :as="UiTextTag.Span" size="xs" tone="subtle">·</UiText>
                <UiText :as="UiTextTag.Span" size="xs" tone="subtle">{{ formatDateTime(ticket.createdAt) }}</UiText>
                <UiBadge size="sm" rounded class="capitalize">{{ ticket.priority }}</UiBadge>
              </UiStack>
            </UiStack>
          </UiStack>
          <ClientStatusBadge :status="ticket.status" />
        </UiStack>
      </UiHeroFrame>

      <!-- The conversation: the client's own messages on the right, staff answers on the left. -->
      <UiBlock class="flex flex-col gap-4" data-testid="ticket-thread">
        <ClientSupportTicketMessage
          :author="authorName"
          :date="formatDateTime(ticket.createdAt)"
          :message="ticket.message"
          :badge="$t('client.tickets.you')"
        />
        <ClientSupportTicketMessage
          v-for="(reply, index) in replies"
          :key="reply.id"
          :author="replyAuthor(reply)"
          :date="formatDateTime(reply.createdAt)"
          :message="reply.message"
          :badge="reply.isStaffReply ? $t('client.tickets.staff') : undefined"
          :staff="reply.isStaffReply"
          :class="riseClass(index + 1)"
        />
        <!-- While staff owe an answer, a quiet typing line says the ticket is with them. -->
        <UiBadge
          v-if="ticket.status !== TicketStatus.Closed && !lastIsStaff"
          rounded
          class="gap-2 self-start animate-rise"
          data-testid="ticket-waiting"
        >
          <UiTypingDots :label="$t('rdPages.ticket.waiting')" class="!py-0" />
          {{ $t('rdPages.ticket.waiting') }}
        </UiBadge>
      </UiBlock>

      <UiCard v-if="ticket.status !== TicketStatus.Closed" class="sticky bottom-4 z-10 border-rd-accent/20 shadow-[var(--rd-shadow-3)] animate-rise">
        <UiStack direction="row" align="center" gap="sm" class="mb-3">
          <UiTile :icon="Reply" :tone="UiTone.Primary" size="md" />
          <UiHeading :level="2" size="subsection">{{ $t('client.tickets.addReply') }}</UiHeading>
        </UiStack>
        <UiForm
          data-testid="ticket-reply-form"
          :error="replyError"
          :success="replySuccess ? $t('client.tickets.replySent') : undefined"
          spacing="md"
          @submit="submitReply"
        >
          <UiTextarea
            v-model="replyMessage"
            :placeholder="$t('client.tickets.replyPlaceholder')"
            :rows="4"
            :resize="false"
            testid="ticket-reply-message"
            required
          />
          <template #actions>
            <UiButton variant="primary" type="submit" :loading="replyLoading" class="shadow-glow-primary" data-testid="ticket-reply-submit">
              <Send v-if="!replyLoading" :size="16" :stroke-width="2" class="mr-2" />
              {{ $t('common.reply') }}
            </UiButton>
          </template>
        </UiForm>
      </UiCard>

      <UiCard v-else padding="sm" class="border-dashed" data-testid="ticket-closed-notice">
        <UiStack direction="row" align="center" justify="center" gap="sm" wrap>
          <Lock :size="16" :stroke-width="2" class="text-rd-muted" aria-hidden="true" />
          <UiText size="sm" tone="subtle" class="text-center">
            {{ $t('client.tickets.closedNotice') }}
            <UiLink tone="primary" data-testid="ticket-new-link" :to="CLIENT_TICKET_NEW_PATH" :underline="false">{{ $t('client.tickets.create') }}</UiLink>
          </UiText>
        </UiStack>
      </UiCard>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * One support ticket: a hero with its subject, number, department, date, priority and status, the
 * conversation as chat bubbles (the client's own on the right, staff answers on the left), a quiet
 * "waiting for support" line while staff owe an answer and, while the ticket is open, a reply form
 * that stays in reach at the bottom of the screen. The ticket is read through the support store;
 * the reply flags and refusal sentence are the store's too.
 */
import { CLIENT_TICKETS_PATH, CLIENT_TICKET_NEW_PATH } from '~/constants/clientRoutes'
import { AlertCircle, ArrowLeft, Lock, MessageSquare, Reply, Send } from 'lucide-vue-next'
import { riseClass } from '~/utils/ui/rowMotion'
import { useSupportStore } from '~/stores/support'
import type { TicketReply } from '~/types/ticketreply'
import { SubmitOutcome } from '~/types/submitoutcome'
import { TicketStatus } from '~/types/ticketstatus'
import { nameOrUnknown } from '~/utils/displayFallback'
import { formatDateTime } from '~/utils/formatDate'
import { UiTextTag, UiTone } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** Translates a key into the active locale. */
const { t } = useI18n()
/** The current route; its params name the record shown. */
const route = useRoute()
/** The signed-in person. */
const { user } = storeToRefs(useAuthStore())

/**
 * The signed-in person's display name, for the author line on their own ticket message.
 *
 * `ClientUser` carries `firstName` and `lastName` rather than a `name`, so the line is composed
 * from those and falls back to the email so the avatar is never an empty circle.
 */
const authorName = computed(() => {
  const person = user.value
  if (!person) {
    return ''
  }

  return `${person.firstName} ${person.lastName}`.trim() || person.email
})

/** The support store: the ticket, the reply flags and the refusal sentences. */
const supportStore = useSupportStore()

usePortalTitle('client.tickets.title', () => (route.params.id ? `#${String(route.params.id)}` : ''))
/** Loading flag and reload function of the data this page reads. */
const { pending, refresh } = await useAsyncData(
  () => `client-ticket-${String(route.params.id)}`,
  () => supportStore.loadTicket(String(route.params.id))
)

/** The ticket being read; null until loaded or after a failed read. */
const ticket = computed(() => supportStore.ticket)

/** The sentence for a failed read. */
const error = computed(() => supportStore.ticketReadError)

/** The replies of the thread, oldest first. */
const replies = computed(() => ticket.value?.replies ?? [])

/** Whether the last word in the thread is staff's, so nobody is waiting on them. */
const lastIsStaff = computed(() => replies.value.at(-1)?.isStaffReply ?? false)

/** Submission state of the reply form; the store owns the loading flag and the refusal. */
const { replyLoading, replyError } = storeToRefs(supportStore)
/** Action that posts a reply to the ticket. */
const { replyToTicket } = supportStore

/** The reply being typed. */
const replyMessage = ref('')

/** True after a reply was accepted, until the next attempt starts. */
const replySuccess = ref(false)

/**
 * The author line of a reply: a staff member's name followed by the "support" tag, or the
 * name the client wrote it under.
 *
 * @param reply - The reply to name the author of.
 * @returns The text shown above the reply.
 */
const replyAuthor = (reply: TicketReply): string => {
  const name = nameOrUnknown(t, reply.authorName)

  return reply.isStaffReply ? `${name} (${t('client.tickets.support')})` : name
}

/**
 * Sends the typed reply through the store and reloads the thread when it was accepted.
 *
 * @returns Resolves when the attempt has ended; a refusal is rendered from `replyError`.
 */
const submitReply = async (): Promise<void> => {
  if (!replyMessage.value.trim()) {
    return
  }
  replySuccess.value = false
  const outcome = await replyToTicket(String(route.params.id), replyMessage.value)
  if (outcome === SubmitOutcome.Sent) {
    replyMessage.value = ''
    replySuccess.value = true
    // Reload the thread so the new reply shows.
    await refresh()
  }
}
</script>
