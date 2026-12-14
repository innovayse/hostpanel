<template>
  <UiLinkCard :to="to" :testid="testid" class="rd-lift relative h-full overflow-hidden !bg-rd-surface !p-4 sm:!p-6">
    <!-- A soft glow that wakes up under the pointer. -->
    <UiDecor class="-right-12 -top-12 h-36 w-36 rounded-full bg-rd-accent/15 opacity-0 blur-2xl transition-opacity duration-500 group-hover:opacity-100" />

    <UiStack gap="md" class="relative h-full">
      <UiStack direction="row" justify="between" align="start" gap="sm">
        <KbTopicTile :name="name" :icon="icon" />
        <UiBadge variant="primary" size="sm" rounded data-testid="support-topic-count">
          {{ countLabel }}
        </UiBadge>
      </UiStack>

      <UiStack gap="xs" class="flex-1">
        <UiText weight="semibold" size="lg" class="transition-colors group-hover:text-rd-accent">
          {{ name }}
        </UiText>
        <UiText v-if="description" size="sm" tone="subtle" class="line-clamp-2">
          {{ description }}
        </UiText>
      </UiStack>

      <UiText :as="UiTextTag.Span" size="sm" tone="primary" weight="medium" class="inline-flex items-center gap-1.5">
        {{ actionLabel }}
        <ArrowRight :size="15" :stroke-width="2" class="transition-transform duration-300 group-hover:translate-x-1" />
      </UiText>
    </UiStack>
  </UiLinkCard>
</template>

<script setup lang="ts">
/**
 * KbCategoryCard: a support topic as one card link (a knowledgebase category, an FAQ topic): the gradient topic tile,
 * a count badge, the name, an optional line about it and a "browse" cue whose arrow slides on hover. The card lifts
 * and a glow wakes in its corner under the pointer.
 */
import type { Component } from 'vue'
import { ArrowRight } from 'lucide-vue-next'
import KbTopicTile from '~/components/kb/TopicTile.vue'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of KbCategoryCard. */
interface Props {
  /** The topic's name. */
  name: string
  /** Route the card opens. */
  to: string
  /** The count shown in the badge, already worded ("12 articles"). */
  countLabel: string
  /** The cue at the bottom ("Browse"). */
  actionLabel: string
  /** One line about the topic. */
  description?: string
  /** An explicit icon; picked from the name when omitted. */
  icon?: Component
  /** `data-testid` of the card. */
  testid?: string
}

withDefaults(defineProps<Props>(), {
  description: undefined,
  icon: undefined,
  testid: undefined,
})
</script>
