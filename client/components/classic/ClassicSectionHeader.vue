<template>
  <UiStack gap="xs" align="center" class="text-center" data-testid="classic-section-header">
    <UiText v-if="eyebrow" :as="UiTextTag.Span" tone="inherit" size="sm" weight="bold" class="rd-eyebrow !text-rd-accent" data-testid="classic-section-header-eyebrow">
      {{ eyebrow }}
    </UiText>
    <UiHeading :level="2" size="bare" class="break-words font-display text-xl sm:text-3xl md:text-4xl font-bold tracking-tight text-rd-text" data-testid="classic-section-header-title">
      {{ title }}
    </UiHeading>
    <UiText v-if="subtitle" tone="inherit" size="lg" class="max-w-[75ch] text-rd-muted" data-testid="classic-section-header-subtitle">
      {{ subtitle }}
    </UiText>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * ClassicSectionHeader: the heading block every classic home section opens with.
 *
 * A small accent eyebrow, a display title and a muted lead line, all centred, on the redesigned
 * tokens. Spacing below it is the caller's (`class="mb-12"`).
 */
import { UiTextTag } from '~/utils/ui/enums'

/** Props of ClassicSectionHeader. */
interface Props {
  /** Small uppercase label above the title. */
  eyebrow?: string
  /** The section title. */
  title: string
  /** Lead line under the title. */
  subtitle?: string
}

defineProps<Props>()
</script>
