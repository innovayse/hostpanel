<template>
  <UiCard data-testid="pending-refund-card">
    <UiStack gap="md">
      <UiStack direction="row" justify="between" align="center" wrap>
        <UiHeading :level="2" size="subsection">{{ $t('client.invoices.pendingRefund.heading') }}</UiHeading>
        <UiBadge variant="warning" rounded data-testid="pending-refund-status">{{ $t('client.invoices.pendingRefund.status') }}</UiBadge>
      </UiStack>

      <UiText size="sm" tone="muted">{{ $t('client.invoices.pendingRefund.intro') }}</UiText>

      <UiStack v-for="(refund, index) in refunds" :key="index" gap="xs" data-testid="pending-refund-row">
        <UiText :as="UiTextTag.Span" weight="medium" data-testid="pending-refund-amount">{{ formatCurrency(refund.amount, { code: refund.currency }) }}</UiText>
        <UiText size="sm" tone="muted" data-testid="pending-refund-date">
          {{ $t('client.invoices.pendingRefund.started', { date: formatDate(refund.createdAt) }) }}
        </UiText>
        <!-- Defense in depth: the API already serves only https links, and only those are ever rendered as a link. -->
        <UiButton
          v-if="claimLink(refund)"
          variant="primary"
          size="sm"
          :href="claimLink(refund)"
          target="_blank"
          rel="noopener noreferrer"
          class="self-start"
          data-testid="pending-refund-claim"
        >
          {{ $t('client.invoices.pendingRefund.claim') }}
        </UiButton>
      </UiStack>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * The refunds of an invoice the gateway accepted and has not paid out yet: amount, when it was started and, when the
 * gateway gave one, the link the client opens to receive the money.
 */
import { formatCurrency } from '~/utils/formatCurrency'
import { formatDate } from '~/utils/formatDate'
import { UiTextTag } from '~/utils/ui/enums'
import type { ClientPendingRefund } from '~/types/clientpendingrefund'

/** Prefix a claim link must have to be rendered as a link. */
const HTTPS_PREFIX = 'https://'

defineProps<{
  /** The pending refunds to show. */
  refunds: ClientPendingRefund[]
}>()

/**
 * The claim link of a refund when it is safe to open.
 *
 * @param refund - The pending refund.
 * @returns The link, or undefined when there is none or it is not `https://`.
 */
const claimLink = (refund: ClientPendingRefund): string | undefined =>
  refund.claimUrl?.toLowerCase().startsWith(HTTPS_PREFIX) ? refund.claimUrl : undefined
</script>
