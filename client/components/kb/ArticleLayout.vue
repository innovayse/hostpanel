<template>
  <UiStack gap="none" :data-testid="testid">
    <!-- Reading progress along the top edge of the window. -->
    <UiDecor class="inset-x-0 top-0 z-50 !fixed h-[3px] origin-left bg-gradient-brand transition-transform duration-150 motion-reduce:transition-none" :style="progressStyle" />

    <!-- Header band -->
    <UiSection padding="sm">
      <UiCard tone="bare" padding="none" class="rd-hero !rounded-[28px] px-5 py-8 sm:px-10 sm:py-12">
        <UiDecor class="rd-grid-bg" />
        <UiDecor class="inset-x-0 top-0 h-px bg-gradient-brand opacity-70" />
        <UiStack gap="md" class="relative w-full">
          <UiReveal>
            <UiBreadcrumbs :items="breadcrumbs" container-class="" />
          </UiReveal>
          <UiStack direction="row" gap="md" align="start">
            <UiReveal v-if="$slots.mark" :step="1" class="hidden sm:block">
              <slot name="mark" />
            </UiReveal>
            <UiStack gap="sm" class="min-w-0 flex-1">
              <UiReveal :step="1">
                <UiHeading :level="1" size="bare" class="break-words text-3xl font-bold tracking-tight text-text-primary sm:text-4xl md:text-5xl" :data-testid="headingTestid">
                  {{ title }}
                </UiHeading>
              </UiReveal>
              <UiReveal :step="2">
                <UiStack direction="row" wrap align="center" gap="xs">
                  <slot name="meta" />
                  <UiText :as="UiTextTag.Span" class="rd-chip !min-h-[28px] !text-xs" data-testid="article-read-time">
                    <Clock :size="13" :stroke-width="2" />
                    {{ t('rdSupport.article.readTime', { n: readMinutes }) }}
                  </UiText>
                </UiStack>
              </UiReveal>
            </UiStack>
          </UiStack>
        </UiStack>
      </UiCard>
    </UiSection>

    <!-- Body with the table of contents and the side column -->
    <UiSection padding="sm">
      <UiStack class="w-full lg:!grid lg:grid-cols-[minmax(0,1fr)_17rem] lg:items-start lg:gap-10" gap="lg">
        <UiStack gap="lg" class="min-w-0">
          <UiReveal :step="3">
            <UiCard padding="none" class="px-5 py-8 sm:px-10 sm:py-10">
              <UiStack ref="bodyRef" gap="none" :class="PROSE_CLASSES">
                <UiRichText :html="html" />
              </UiStack>
            </UiCard>
          </UiReveal>
          <slot name="after" />
        </UiStack>

        <UiStack :as="UiStackTag.Aside" gap="lg" class="lg:sticky lg:top-24">
          <UiCard v-if="hasToc" padding="md" class="hidden lg:block">
            <KbArticleToc :html="html" :active="activeHeading" @go="goTo" />
          </UiCard>
          <slot name="aside" />
          <UiButton variant="ghost" size="sm" class="self-start" data-testid="article-to-top" @click="toTop">
            <ArrowUp :size="14" :stroke-width="2" class="mr-1.5" />
            {{ t('rdSupport.article.toTop') }}
          </UiButton>
        </UiStack>
      </UiStack>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * KbArticleLayout: the reading page shared by a knowledgebase article and an announcement.
 *
 * A hero header (breadcrumbs, an optional `mark` such as a date leaf, the h1, the `meta` chips and a read-time
 * estimate), then the body in a card at a readable line length with comfortable type, and on wide screens a sticky
 * side column with the "on this page" list (h2/h3 of the body, the one being read highlighted) above the `aside` slot
 * (related items, help). `after` sits under the body (the helpful vote). A thin gradient bar along the top edge shows
 * how far the reader is.
 */
import type { ComponentPublicInstance } from 'vue'
import { ArrowUp, Clock } from 'lucide-vue-next'
import KbArticleToc from '~/components/kb/ArticleToc.vue'
import { plainDescription } from '~/utils/seoTitle'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** One step of the trail above the title. */
interface Crumb {
  /** Text shown. */
  label: string
  /** Route; omit for the current page. */
  to?: string
}

/** Props of KbArticleLayout. */
interface Props {
  /** The h1. */
  title: string
  /** The body as HTML, rendered through the allow-list. */
  html: string
  /** The trail after Home. */
  breadcrumbs: Crumb[]
  /** `data-testid` of the page. */
  testid?: string
  /** `data-testid` of the h1. */
  headingTestid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  testid: 'article-layout',
  headingTestid: 'article-heading',
})

/** Translates a key in the active language. */
const { t } = useI18n()

/** Reading speed for the estimate, in words per minute. */
const WORDS_PER_MINUTE = 200

/**
 * Typography of the body: a readable measure, relaxed leading, larger text, and headings that leave room above when
 * scrolled to under the sticky header.
 */
const PROSE_CLASSES = [
  'max-w-[75ch] text-[1.0625rem] leading-8',
  '[&_h2]:scroll-mt-28 [&_h3]:scroll-mt-28',
  '[&_p]:my-4 [&_li]:my-1.5 [&_img]:my-6 [&_img]:rounded-xl',
  '[&_a]:font-medium [&_a]:text-text-accent [&_a]:underline [&_a]:underline-offset-4',
  '[&_blockquote]:my-6 [&_blockquote]:border-l-4 [&_blockquote]:border-primary-500/50 [&_blockquote]:pl-4 [&_blockquote]:italic',
  '[&_pre]:my-6 [&_pre]:overflow-x-auto [&_pre]:rounded-xl [&_pre]:p-4',
].join(' ')

/** The body wrapper, whose h2/h3 headings the table of contents points at. */
const bodyRef = ref<ComponentPublicInstance | null>(null)

/** How far the reader has scrolled, 0 to 1. */
const progress = ref(0)

/** Place of the heading being read, or -1 above the first. */
const activeHeading = ref(-1)

/** Estimated minutes to read the body, at least one. */
const readMinutes = computed(() => {
  const words = plainDescription(props.html, Number.MAX_SAFE_INTEGER).split(/\s+/).filter(Boolean).length
  return Math.max(1, Math.round(words / WORDS_PER_MINUTE))
})

/** Whether the body has enough headings for a table of contents. */
const hasToc = computed(() => /<h[23][\s>]/i.test(props.html))

/** The progress bar's scale. */
const progressStyle = computed(() => ({ transform: `scaleX(${progress.value})` }))

/**
 * The h2/h3 headings in the rendered body.
 *
 * @returns The heading elements, in document order.
 */
const headings = (): HTMLElement[] => {
  const root = bodyRef.value?.$el as HTMLElement | undefined
  return root ? Array.from(root.querySelectorAll<HTMLElement>('h2, h3')) : []
}

/**
 * Scrolls to a heading of the body.
 *
 * @param index - Its place among the body's h2/h3 headings.
 */
const goTo = (index: number): void => {
  headings()[index]?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

/** Scrolls back to the top of the page. */
const toTop = (): void => {
  window.scrollTo({ top: 0, behavior: 'smooth' })
}

/** Updates the progress bar and the active heading from the scroll position. */
const onScroll = (): void => {
  const doc = document.documentElement
  const max = doc.scrollHeight - window.innerHeight
  progress.value = max > 0 ? Math.min(1, Math.max(0, window.scrollY / max)) : 0
  let current = -1
  headings().forEach((heading, index) => {
    if (heading.getBoundingClientRect().top < 140) {
      current = index
    }
  })
  activeHeading.value = current
}

onMounted(() => {
  window.addEventListener('scroll', onScroll, { passive: true })
  onScroll()
})

onUnmounted(() => {
  window.removeEventListener('scroll', onScroll)
})
</script>
