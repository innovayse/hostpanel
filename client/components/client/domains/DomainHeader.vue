<template>
  <UiHeroFrame data-testid="domain-header">
    <UiStack direction="row" align="center" justify="between" wrap gap="lg">
      <UiStack direction="row" align="center" class="min-w-0 max-w-full">
        <UiTile :icon="Globe" size="xl" class="rounded-card bg-gradient-brand text-on-brand shadow-glow-primary" />
        <UiStack gap="none" class="min-w-0">
          <UiStack direction="row" align="center" gap="sm" wrap>
            <UiHeading :level="1" size="section" class="break-all font-display tracking-tight">{{ fullName }}</UiHeading>
            <ClientStatusBadge :status="domain.status" />
          </UiStack>
          <UiText size="sm" tone="muted">{{ $t('client.domains.expires') }} {{ formatDate(domain.expiresAt) }}</UiText>
        </UiStack>
      </UiStack>
      <UiCopyButton
        :value="fullName"
        :label="`${$t('common.copy')}: ${fullName}`"
        :copied-label="$t('common.copied')"
        testid="domain-copy-name"
      />
    </UiStack>

    <!-- How much of the registration period is left: a gradient bar that runs out as the expiry nears. -->
    <UiBlock v-if="lifePercent !== null" class="mt-5 border-t border-border pt-5" data-testid="domain-lifetime">
      <UiStack direction="row" align="center" justify="between" gap="sm" class="mb-2">
        <UiText :as="UiTextTag.Span" size="xs" tone="subtle" weight="semibold" class="uppercase tracking-wide">{{ $t('rdPages.domain.lifetime') }}</UiText>
        <UiText :as="UiTextTag.Span" size="sm" weight="semibold" :tone="daysLeft !== null && daysLeft <= EXPIRING_SOON_DAYS ? 'danger' : 'default'" class="tabular-nums">
          {{ $t('rdPages.domain.daysLeft', { count: Math.max(0, daysLeft ?? 0) }) }}
        </UiText>
      </UiStack>
      <UiProgress :value="lifePercent" :label="$t('rdPages.domain.lifetime')" :tone="barTone" />
    </UiBlock>

    <UiGrid :as="UiGridTag.Dl" cols="4" gap="md" class="mt-5 border-t border-border pt-5">
      <UiDescriptionItem :label="$t('rdPages.domain.registered')" :value="formatDate(domain.registeredAt)" value-class="font-medium" />
      <UiDescriptionItem :label="$t('rdPages.domain.nextDue')" :value="formatDate(domain.nextDueDate)" value-class="font-medium" />
      <UiDescriptionItem :label="$t('rdPages.domains.autoRenew')">
        <UiBlock as="span" class="inline-flex items-center gap-1.5 font-medium">
          <UiLiveDot :tone="domain.autoRenew ? UiTone.Success : UiTone.Default" :live="domain.autoRenew" />
          {{ domain.autoRenew ? $t('rdPages.common.on') : $t('rdPages.common.off') }}
        </UiBlock>
      </UiDescriptionItem>
      <UiDescriptionItem :label="$t('rdPages.domains.locked')">
        <UiBlock as="span" class="inline-flex items-center gap-1.5 font-medium">
          <component :is="domain.isLocked ? Lock : LockOpen" :size="14" :stroke-width="2" :class="domain.isLocked ? 'text-status-green' : 'text-status-yellow'" aria-hidden="true" />
          {{ domain.isLocked ? $t('rdPages.common.on') : $t('rdPages.common.off') }}
        </UiBlock>
      </UiDescriptionItem>
    </UiGrid>
  </UiHeroFrame>
</template>

<script setup lang="ts">
/**
 * DomainHeader. The hero of the domain detail page: a brand tile, the domain name with its status
 * badge and a copy button, the expiry date, a bar of how much of the registration period is left
 * and a strip of facts (registered, next due, auto-renew, registrar lock).
 */
import { Globe, Lock, LockOpen } from 'lucide-vue-next'
import type { DomainDetail } from '~/types/domaindetail'
import { EXPIRING_SOON_DAYS } from '~/utils/domainExpiry'
import { formatDate } from '~/utils/formatDate'
import { UiGridTag, UiTextTag, UiTone } from '~/utils/ui/enums'

/** Props of DomainHeader. */
interface Props {
  /** The domain being shown. */
  domain: DomainDetail
  /** The full domain name. */
  fullName: string
}

/** The props of the component. */
const props = defineProps<Props>()

/** Milliseconds in a day. */
const MS_PER_DAY = 86_400_000

/**
 * Reads an API date as a time stamp.
 *
 * @param value - ISO 8601 date.
 * @returns Milliseconds since the epoch, or null for a missing or unparseable date.
 */
const stamp = (value: string | null | undefined): number | null => {
  const time = value ? new Date(value).getTime() : Number.NaN
  return Number.isFinite(time) && time > 0 ? time : null
}

/** Whole days until the domain expires; null without a usable expiry date. */
const daysLeft = computed<number | null>(() => {
  const expires = stamp(props.domain.expiresAt)
  return expires === null ? null : Math.ceil((expires - Date.now()) / MS_PER_DAY)
})

/** Share of the registration period still left, 0 to 100; null without both dates. */
const lifePercent = computed<number | null>(() => {
  const start = stamp(props.domain.registeredAt)
  const end = stamp(props.domain.expiresAt)
  if (start === null || end === null || end <= start) {
    return null
  }
  return Math.min(100, Math.max(0, ((end - Date.now()) / (end - start)) * 100))
})

/** Colour of the bar: red inside the warning window, amber in the last quarter, brand otherwise. */
const barTone = computed<UiTone>(() => {
  if (daysLeft.value !== null && daysLeft.value <= EXPIRING_SOON_DAYS) {
    return UiTone.Danger
  }
  return (lifePercent.value ?? 100) < 25 ? UiTone.Warning : UiTone.Primary
})
</script>
