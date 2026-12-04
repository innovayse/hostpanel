<script setup lang="ts">
/**
 * Free trials card of the dashboard: how many running trials end within a week and a row for each of the soonest
 * ones (client over product, days left), linking to the service, with a link to every running trial. While the
 * trials load the title row stays and the rows are drawn with bars where the values go.
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiCard from '@/components/ui/UiCard.vue'
import UiEmptyState from '@/components/ui/UiEmptyState.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiLink from '@/components/ui/UiLink.vue'
import UiSkeletonBar from '@/components/ui/UiSkeletonBar.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { placeholderRows } from '@/lib/placeholderRows'
import { AppRoute, ClientSection, clientItemPath } from '@/lib/routes'
import type { ExpiringTrial } from '@/types/expiringtrial'
import { TrialStatus } from '@/types/trialstatus'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiCardPadding, UiCardRadius } from '@/utils/ui/card'
import { UiAlignItems, UiDirection, UiGap, UiJustify, UiStackTag } from '@/utils/ui/layout'
import { UiSize } from '@/utils/ui/size'
import { UiHeadingVariant, UiTextTag, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

/** Props for DashboardExpiringTrials. */
const props = defineProps<{
  /** The soonest ending trials, soonest first. */
  trials: ExpiringTrial[]
  /** How many trials end within a week, listed or not. */
  total: number
  /** Whether the trials are still loading. */
  loading: boolean
}>()

const { t } = useI18n()

/** How many placeholder rows the card draws while the trials load (the dashboard asks for this many). */
const PLACEHOLDER_ROWS = 4

/** The address of the service list narrowed to the running trials. */
const ALL_TRIALS_PATH = `${AppRoute.Services}?trialStatus=${TrialStatus.Active}`

/** True until the first read has answered: the rows are drawn with placeholders. */
const initialLoading = computed<boolean>(() => props.loading && props.trials.length === 0)

/** The rows of the list: the trials, or null placeholders while they load. */
const rows = computed(() => placeholderRows(props.trials, initialLoading.value, PLACEHOLDER_ROWS))
</script>

<template>
  <UiCard :padding="UiCardPadding.None" :radius="UiCardRadius.Panel" :aria-busy="initialLoading ? 'true' : undefined" class="p-5.5" data-testid="dashboard-expiring-trials">
    <template #header>
      <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between" class="mb-2.5">
        <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :gap="UiGap.Sm">
          <UiHeading :level="2" :variant="UiHeadingVariant.Card">{{ t('dashboard.expiringTrials.title') }}</UiHeading>
          <UiBadge v-if="total > 0" :tone="UiTone.Neutral" small data-testid="dashboard-expiring-trials-total">{{ total }}</UiBadge>
        </UiStack>
        <UiLink :to="ALL_TRIALS_PATH" :variant="UiButtonVariant.Link" :size="UiSize.Sm" data-testid="dashboard-expiring-trials-all">
          {{ t('shared.viewAll') }}
        </UiLink>
      </UiStack>
    </template>
    <UiEmptyState v-if="!initialLoading && trials.length === 0" compact :title="t('dashboard.expiringTrials.empty')" data-testid="dashboard-expiring-trials-empty" />
    <UiStack v-else :as="UiStackTag.Ul" :gap="UiGap.None">
      <UiStack
        v-for="(trial, index) in rows"
        :key="trial?.serviceId ?? `placeholder-${index}`"
        :as="UiStackTag.Li"
        :direction="UiDirection.Row"
        :align="UiAlignItems.Center"
        :justify="UiJustify.Between"
        :gap="UiGap.Sm"
        class="h-12 border-t border-border-subtle text-sm"
      >
        <UiSkeletonBar v-if="trial === null" class="h-3.5 w-3/4 rounded-md" aria-hidden="true" />
        <template v-else>
          <UiStack :align="UiAlignItems.Start" :gap="UiGap.None" class="min-w-0">
            <UiLink
              :to="clientItemPath(trial.clientId, ClientSection.Services, trial.serviceId)"
              :variant="UiButtonVariant.Link"
              :size="UiSize.Sm"
              class="max-w-full truncate"
              :data-testid="`dashboard-trial-${trial.serviceId}`"
            >
              {{ trial.clientName }}
            </UiLink>
            <UiText :as="UiTextTag.Span" :tone="UiTextTone.Muted" class="max-w-full truncate text-xs">{{ trial.domain ?? trial.productName }}</UiText>
          </UiStack>
          <UiText :as="UiTextTag.Span" :tone="UiTextTone.Plain" class="shrink-0 tabular-nums">
            {{ t('dashboard.expiringTrials.daysLeft', { days: trial.trialDaysLeft }) }}
          </UiText>
        </template>
      </UiStack>
    </UiStack>
  </UiCard>
</template>
