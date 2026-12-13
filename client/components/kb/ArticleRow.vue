<template>
  <!-- Knowledgebase article list row -->
  <UiLink
    :to="localePath(siteKnowledgebaseArticlePath(article.id))"
    tone="inherit"
    :underline="false"
    :testid="`kb-article-${article.id}`"
    class="group flex items-center gap-4 px-5 py-4 !opacity-100 transition-colors hover:bg-surface-hover [.tpl-classic_&]:hover:bg-classic-surface-2"
  >
    <UiTile
      :icon="FileText"
      :size="compact ? 'md' : 'lg'"
      class="bg-primary-500/10 text-text-accent transition-transform duration-300 group-hover:scale-105 [.tpl-classic_&]:bg-classic-brand-soft [.tpl-classic_&]:text-classic-brand"
    />
    <UiStack gap="none" class="min-w-0 flex-1">
      <UiText
        :as="UiTextTag.Span"
        :size="compact ? 'sm' : 'md'"
        weight="semibold"
        tone="inherit"
        :truncate="compact"
        class="block text-text-primary transition-colors group-hover:text-text-accent [.tpl-classic_&]:text-classic-ink [.tpl-classic_&]:group-hover:text-classic-brand"
        data-testid="kb-article-title"
      >
        {{ article.title }}
      </UiText>
      <UiText
        v-if="article.excerpt && !compact"
        :as="UiTextTag.Span"
        size="sm"
        tone="subtle"
        class="mt-0.5 line-clamp-2 block [.tpl-classic_&]:text-classic-muted"
        data-testid="kb-article-excerpt"
      >
        {{ article.excerpt }}…
      </UiText>
    </UiStack>
    <ChevronRight
      :size="18"
      :stroke-width="2"
      class="shrink-0 text-text-muted transition-all duration-300 group-hover:translate-x-1 group-hover:text-text-accent"
    />
  </UiLink>
</template>

<script setup lang="ts">
/**
 * Reusable article list row for the knowledgebase index, category and article pages.
 * Displays an icon tile, the title and the plain-text excerpt the backend lists, with an arrow that slides on hover;
 * `compact` drops the excerpt for a side list. Under the classic template the row is charcoal text on a neutral hover
 * with the brand colour for the icon and the hovered title.
 */

import { ChevronRight, FileText } from 'lucide-vue-next'
import { siteKnowledgebaseArticlePath } from '~/constants/siteRoutes'
import type { KbArticleSummary } from '~/types/kbarticlesummary'
import { UiTextTag } from '~/utils/ui/enums'

/** Props of ArticleRow. */
interface Props {
  /** Article data. */
  article: KbArticleSummary
  /** One-line row without the excerpt, for a side list. */
  compact?: boolean
}

withDefaults(defineProps<Props>(), {
  compact: false,
})

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()
</script>
