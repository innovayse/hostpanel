<template>
  <UiCard tone="bare" padding="lg" role="alert" class="relative overflow-hidden !rounded-[var(--rd-r-lg)] border-rd-bad/30 bg-rd-bad/12 animate-rise" :data-testid="testid ? `${testid}-panel` : undefined">
    <UiDecor class="-right-16 -top-16 h-48 w-48 rounded-full bg-rd-bad/10 blur-3xl" />
    <div class="relative flex flex-wrap items-start gap-4">
      <UiTile :icon="AlertTriangle" :tone="UiTone.Danger" size="lg" />
      <div class="min-w-0 flex-1">
        <UiText weight="semibold">{{ title || $t('rdPages.states.errorTitle') }}</UiText>
        <UiText size="sm" tone="danger" class="mt-1 break-words" :data-testid="testid">{{ message }}</UiText>
      </div>
      <UiButton
        v-if="retryable"
        :variant="UiButtonVariant.Secondary"
        size="sm"
        :loading="loading"
        :data-testid="testid ? `${testid}-retry` : undefined"
        @click="emit('retry')"
      >
        <RefreshCw :size="14" :stroke-width="2" class="mr-1.5" />
        {{ $t('common.retry') }}
      </UiButton>
    </div>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * UiErrorPanel. A list or page that could not be read: a red-tinted panel with a warning tile, a headline, the API's own
 * sentence and, when the page can ask again, a retry button. Used instead of an empty state, which a failure would
 * otherwise be indistinguishable from.
 */
import { AlertTriangle, RefreshCw } from 'lucide-vue-next'
import { UiButtonVariant, UiTone } from '~/utils/ui/enums'

/** Props of UiErrorPanel. */
interface Props {
  /** The sentence the API gave for the failure. */
  message: string
  /** Headline; a generic "something went wrong" when unset. */
  title?: string
  /** Whether a retry button is offered. */
  retryable?: boolean
  /** Whether the retry is in flight. */
  loading?: boolean
  /**
   * `data-testid` of the API's sentence, so a check reads the message alone; the panel gets the `-panel` suffix and
   * the retry button the `-retry` suffix.
   */
  testid?: string
}

withDefaults(defineProps<Props>(), {
  title: undefined,
  retryable: false,
  loading: false,
  testid: undefined,
})

/** Events of UiErrorPanel. */
const emit = defineEmits<{
  /** The reader asked to read the page again. */
  retry: []
}>()
</script>
