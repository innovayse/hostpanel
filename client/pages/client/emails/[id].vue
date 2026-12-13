<template>
  <UiStack gap="lg">
    <UiBackLink :to="CLIENT_EMAILS_PATH" :label="$t('client.emails.backTo')" testid="email-back" />

    <UiStack v-if="pending">
      <UiSkeleton class="h-28 !rounded-panel" shape="block" />
      <UiSkeleton class="h-96 !rounded-panel" shape="block" />
    </UiStack>

    <UiCard v-else-if="error || !email" class="animate-rise">
      <UiEmptyState :icon="AlertCircle" :title="$t('client.emails.notFound')" :description="error || undefined">
        <UiButton :to="CLIENT_EMAILS_PATH" variant="subtle" data-testid="email-not-found-back">
          <ArrowLeft :size="16" :stroke-width="2" class="mr-2" />
          {{ $t('client.emails.backTo') }}
        </UiButton>
      </UiEmptyState>
    </UiCard>

    <template v-else>
      <UiHeroFrame data-testid="email-header">
        <UiStack direction="row" align="center" gap="md">
          <UiTile :icon="Mail" size="xl" class="rounded-card bg-gradient-brand text-on-brand shadow-glow-primary" />
          <UiStack gap="none" class="min-w-0">
            <UiHeading :level="1" size="section" class="break-words font-display tracking-tight">{{ email.subject }}</UiHeading>
            <UiStack direction="row" align="center" gap="xs" class="text-text-muted">
              <Clock :size="14" :stroke-width="2" aria-hidden="true" />
              <UiText :as="UiTextTag.Span" size="sm" tone="subtle">{{ formatDateTime(email.sentAt) }}</UiText>
            </UiStack>
          </UiStack>
        </UiStack>
      </UiHeroFrame>

      <!-- The message itself, in a frame styled like a mail window so it reads as the original. -->
      <UiCard padding="none" class="overflow-hidden rounded-panel animate-rise [animation-delay:120ms]">
        <UiBlock class="flex items-center gap-1.5 border-b border-border bg-surface-row px-4 py-2.5" aria-hidden="true">
          <UiBlock as="span" class="h-2.5 w-2.5 rounded-full bg-status-red/60" />
          <UiBlock as="span" class="h-2.5 w-2.5 rounded-full bg-status-yellow/60" />
          <UiBlock as="span" class="h-2.5 w-2.5 rounded-full bg-status-green/60" />
        </UiBlock>
        <ClientEmailsEmailFrame :html="email.body" :title="$t('client.emails.messageFrame')" />
      </UiCard>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * One email from the client's history: a hero with its subject and date and the message body in
 * a mail-window frame, which is a sandboxed frame because it is untrusted markup. The message is
 * read through the client store.
 */
import { CLIENT_EMAILS_PATH } from '~/constants/clientRoutes'
import { AlertCircle, ArrowLeft, Clock, Mail } from 'lucide-vue-next'
import { useClientStore } from '~/stores/client'
import { formatDateTime } from '~/utils/formatDate'
import { UiTextTag } from '~/utils/ui/enums'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** The current route; its params name the record shown. */
const route = useRoute()

/** The client store that owns the email and its failure sentence. */
const store = useClientStore()
/** Loading flag of the data this page reads. */
const { pending } = await useAsyncData(
  () => `client-email-${String(route.params.id)}`,
  () => store.loadEmail(String(route.params.id))
)

/** The message being read; null until loaded. */
const email = computed(() => store.email)

/** The sentence for a failed read. */
const error = computed(() => store.emailError)
</script>
