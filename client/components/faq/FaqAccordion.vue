<template>
  <UiStack gap="sm" :data-testid="testid">
    <UiScrollReveal v-for="(faq, index) in items" :key="faq.id" :step="index">
      <UiCard
        padding="none"
        :class="['overflow-hidden transition duration-300', isOpen(faq.id) ? 'border-primary-500/40 shadow-elevation-card ring-1 ring-primary-500/10' : 'hover:border-border-strong']"
        :data-testid="`faq-item-${faq.id}`"
      >
        <UiButton
          variant="bare"
          full-width
          class="!justify-start gap-4 !whitespace-normal px-5 py-4 !text-left sm:px-6"
          :aria-expanded="isOpen(faq.id)"
          :aria-controls="`faq-answer-${faq.id}`"
          :data-testid="`ui-accordion-toggle-${index}`"
          @click="toggle(faq.id)"
        >
          <UiTile
            :size="'md'"
            :class="['transition-colors duration-300', isOpen(faq.id) ? 'bg-gradient-brand text-on-brand' : 'bg-primary-500/10 text-text-accent']"
          >
            <HelpCircle :size="16" :stroke-width="2" />
          </UiTile>
          <UiText :as="UiTextTag.Span" weight="semibold" class="min-w-0 flex-1 break-words text-left">
            {{ faq.question }}
          </UiText>
          <ChevronDown
            :size="20"
            :stroke-width="2"
            :class="['shrink-0 text-text-muted transition-transform duration-300', isOpen(faq.id) ? 'rotate-180 text-text-accent' : '']"
          />
        </UiButton>

        <!-- The answer: always in the page for crawlers; the grid row animates from 0fr to 1fr, so any length opens smoothly. -->
        <UiStack
          :id="`faq-answer-${faq.id}`"
          gap="none"
          :class="['grid transition-[grid-template-rows,opacity] duration-300 ease-out motion-reduce:transition-none', isOpen(faq.id) ? 'grid-rows-[1fr] opacity-100' : 'grid-rows-[0fr] opacity-0']"
          :aria-hidden="!isOpen(faq.id)"
        >
          <UiStack gap="none" class="min-h-0 overflow-hidden">
            <UiText tone="muted" class="whitespace-pre-line border-t border-border px-5 py-4 leading-relaxed sm:pl-[4.5rem] sm:pr-6">
              {{ faq.answer }}
            </UiText>
          </UiStack>
        </UiStack>
      </UiCard>
    </UiScrollReveal>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * FaqAccordion: the questions of the FAQ pages as cards that open one at a time.
 *
 * Each answer stays in the markup (so crawlers and the FAQ structured data agree with what is on the page) and opens
 * with a smooth height change: the answer sits in a one-row grid whose row animates between `0fr` and `1fr`, which
 * works for any length, unlike a fixed max-height. The open card gets a brand edge and a gradient tile; cards rise in
 * as they scroll into view.
 */
import { ChevronDown, HelpCircle } from 'lucide-vue-next'
import type { FAQ } from '~/types/faq'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of FaqAccordion. */
interface Props {
  /** The questions to list, in display order. */
  items: FAQ[]
  /** Open the first question on first render. */
  openFirst?: boolean
  /** `data-testid` of the list. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  openFirst: false,
  testid: 'faq-accordion',
})

/** The id of the open question, or null when all are closed. */
const openId = ref<number | null>(props.openFirst ? (props.items[0]?.id ?? null) : null)

/**
 * Whether a question is open.
 *
 * @param id - The question's id.
 * @returns True when its answer shows.
 */
const isOpen = (id: number): boolean => openId.value === id

/**
 * Opens a closed question (closing the other) or closes the open one.
 *
 * @param id - The question's id.
 */
const toggle = (id: number): void => {
  openId.value = openId.value === id ? null : id
}
</script>
