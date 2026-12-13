<template>
  <UiStack v-if="entries.length > 1" :as="UiStackTag.Nav" gap="xs" :aria-label="t('rdSupport.article.toc')" data-testid="kb-article-toc">
    <UiText :as="UiTextTag.Span" class="rd-eyebrow inline-flex items-center gap-2">
      <ListTree :size="14" :stroke-width="2" />
      {{ t('rdSupport.article.toc') }}
    </UiText>
    <UiStack gap="none" class="border-l border-border">
      <UiButton
        v-for="entry in entries"
        :key="entry.index"
        variant="bare"
        size="sm"
        :class="['-ml-px !justify-start border-l-2 py-1.5 text-left !whitespace-normal transition-colors', entry.level === 3 ? 'pl-6' : 'pl-3', entry.index === active ? 'border-primary-500 font-medium text-text-accent' : 'border-transparent text-text-muted hover:border-border-strong hover:text-text-primary']"
        :data-testid="`kb-article-toc-${entry.index}`"
        @click="emit('go', entry.index)"
      >
        {{ entry.text }}
      </UiButton>
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * KbArticleToc: the "on this page" list beside an article, built from the h2 and h3 headings of its HTML body (read
 * through the same allow-list parser `UiRichText` renders with, so the list and the page agree). A click emits `go`
 * with the heading's place among the body's h2/h3 headings; the page scrolls to it. `active` marks the heading the
 * reader is at. Hidden when the article has fewer than two headings.
 */
import { ListTree } from 'lucide-vue-next'
import { UiRichNodeType, UiStackTag, UiTextTag } from '~/utils/ui/enums'
import { parseRichText } from '~/utils/ui/richText'
import type { RichNode } from '~/utils/ui/richText'

/** Props of KbArticleToc. */
interface Props {
  /** The article's HTML body. */
  html: string
  /** Place of the heading being read, or -1. */
  active?: number
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  active: -1,
})

/** Events of KbArticleToc. */
const emit = defineEmits<{
  /** Scroll to the heading at this place among the body's h2/h3 headings. */
  go: [index: number]
}>()

/** Translates a key in the active language. */
const { t } = useI18n()

/** One heading of the table of contents. */
interface TocEntry {
  /** Place among the body's h2/h3 headings. */
  index: number
  /** 2 or 3. */
  level: number
  /** The heading's text. */
  text: string
}

/**
 * The plain text of a node and everything under it.
 *
 * @param node - The parsed node.
 * @returns Its text, without markup.
 */
const textOf = (node: RichNode): string => (node.type === UiRichNodeType.Text ? node.text : node.children.map(textOf).join(''))

/** The h2 and h3 headings of the body, in document order. */
const entries = computed<TocEntry[]>(() => {
  const found: TocEntry[] = []
  /**
   * Collects the headings under a list of nodes.
   *
   * @param nodes - The nodes to walk.
   */
  const walk = (nodes: RichNode[]): void => {
    for (const node of nodes) {
      if (node.type !== UiRichNodeType.Element) {
        continue
      }
      if (node.tag === 'h2' || node.tag === 'h3') {
        const text = textOf(node).trim()
        found.push({ index: found.length, level: node.tag === 'h2' ? 2 : 3, text })
        continue
      }
      walk(node.children)
    }
  }
  walk(parseRichText(props.html))
  return found.filter(entry => entry.text)
})
</script>
