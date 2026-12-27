<template>
  <UiStack gap="xs" class="plugin-header" data-testid="plugin-header-block">
    <UiStack v-if="block.compact" direction="row" gap="md" align="center" wrap class="plugin-header-bar relative overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface px-3 py-2 shadow-[var(--rd-shadow-1)] transition duration-base ease-out hover:shadow-[var(--rd-shadow-2)] sm:px-4" data-testid="plugin-header-compact">
      <UiBackLink v-if="back" :to="back.to" :label="back.label" compact testid="plugin-page-back" />
      <UiStack v-if="title || subtitle" gap="none" class="min-w-0 flex-1 basis-40">
        <UiText :as="UiTextTag.P" size="lg" weight="semibold" class="truncate tracking-tight" data-testid="plugin-header">{{ title }}</UiText>
        <UiText v-if="subtitle" :as="UiTextTag.P" size="xs" tone="muted" class="truncate font-mono" data-testid="plugin-header-subtitle">{{ subtitle }}</UiText>
      </UiStack>
      <UiStack v-if="actions.length" direction="row" gap="xs" align="center" wrap class="ml-auto max-w-full" data-testid="plugin-header-actions">
        <PluginBlock v-for="action in barActions" :key="action.key" :block="action.block" />
        <PluginActionMenu v-if="menuActions.length" :actions="menuActions" />
      </UiStack>
    </UiStack>
    <!-- Inside a host page the card around the view already says where it is: a section title, not the page title. -->
    <UiStack v-else-if="embedded" direction="row" gap="md" align="center" wrap data-testid="plugin-header-embedded">
      <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Subsection" class="min-w-0 truncate" data-testid="plugin-header">{{ title }}</UiHeading>
      <UiStack v-if="actions.length" direction="row" gap="md" align="center" wrap class="ml-auto">
        <PluginBlock v-for="action in actions" :key="action.key" :block="action.block" />
      </UiStack>
    </UiStack>
    <UiPageHeader v-else :title="title" class="!mb-0" data-testid="plugin-header">
      <template v-if="actions.length" #actions>
        <PluginBlock v-for="action in actions" :key="action.key" :block="action.block" />
      </template>
    </UiPageHeader>
    <UiText
      v-if="message?.text"
      :key="message.text"
      size="xs"
      :tone="message.failed ? 'danger' : 'success'"
      class="plugin-header-message sm:text-right"
      data-testid="plugin-header-message"
    >{{ message.text }}</UiText>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginHeaderBlock: a plugin view's title, with its action buttons beside it. The title is interpolated, never
 * bound as HTML. Each action is drawn through PluginBlock, so its own `visibleWhen` applies like any block's.
 *
 * The sentence an action answers with is shown once, on one line under the whole header, not under its button: a
 * sentence inside one button's column made that column taller than the others and the row's buttons fell out of
 * line. The latest action's sentence replaces the previous one.
 *
 * In an embedded view (a slot widget on a host page) the header is a section title at the h2 level with its actions
 * beside it, not the page title.
 *
 * A `compact` header is one slim line for the top of a workspace page: the page's back link, a title and a smaller line
 * read from routes (`titleSource`, `subtitleSource`), and on the right whatever `actions` lines up, any block kind, on a
 * raised bar. Its primary action is the page's decisive one and is drawn as the brand button (see PluginActionBlock); two
 * or more other actions stand behind one "..." button (PluginActionMenu), so the bar stays one line and names one thing to do.
 *
 * The header rises into place; the compact bar carries a thin brand line along its top edge with a soft glow under it,
 * and each new action sentence fades in. Motion is off for readers who ask for less.
 */
import { providePluginActionMessages, usePluginBackLink, usePluginEmbedded, usePluginSource } from '~/composables/usePluginView'
import type { PluginActionBlock, PluginBlock, PluginHeaderBlock } from '~/types/pluginblock'
import { PluginBlockKind } from '~/types/pluginblockkind'
import { PluginBlockTone } from '~/types/pluginblocktone'
import { UiHeadingLevel, UiHeadingSize, UiTextTag } from '~/utils/ui/enums'
import { PLUGIN_COMPACT_HEADER_KEY } from '~/components/plugin/compactHeader'

/** Props of PluginHeaderBlock. */
interface Props {
  /** The block. */
  block: PluginHeaderBlock
}

/** The props. */
const props = defineProps<Props>()

/** Whether the view sits inside a host page, which gets the section header. */
const embedded = usePluginEmbedded()

/** The page's back link, which a compact header draws on its own line. */
const back = usePluginBackLink()

/** The title read, when the view names a source for it. */
const { value: titleRead } = usePluginSource(() => props.block.titleSource, () => props.block.id)

/** The smaller line read, when the view names a source for it. */
const { value: subtitleRead } = usePluginSource(() => props.block.subtitleSource, () => props.block.id)

/** The title shown: what was read, else what the view wrote. */
const title = computed(() => (typeof titleRead.value === 'string' && titleRead.value !== '' ? titleRead.value : props.block.title ?? ''))

/** The smaller line shown; empty for none. */
const subtitle = computed(() => (typeof subtitleRead.value === 'string' ? subtitleRead.value : ''))

provide(PLUGIN_COMPACT_HEADER_KEY, props.block.compact === true)

/** The last sentence one of the header's actions answered with; null until one has. */
const message = providePluginActionMessages()

/**
 * The actions, each keyed by its id or kind; position is added because a header may repeat a kind but a view document
 * never reorders its actions.
 */
const actions = computed(() => (props.block.actions ?? []).map((action, position) => ({
  key: `${action.id ?? action.kind}:${position}`,
  block: action,
})))

/**
 * Whether a block is an action that is not the bar's decisive one.
 *
 * @param block - The block.
 * @returns True for an action in any style but primary.
 */
const isSecondaryAction = (block: PluginBlock): block is PluginActionBlock =>
  block.kind === PluginBlockKind.Action && block.style !== PluginBlockTone.Primary

/** The secondary actions of the compact bar, when there are enough of them for a menu; a single one stays a button. */
const menuActions = computed<PluginActionBlock[]>(() => {
  const secondary = (props.block.actions ?? []).filter(isSecondaryAction)
  return secondary.length > 1 ? secondary : []
})

/** What the compact bar draws in the open: every block that is not in the menu. */
const barActions = computed(() => actions.value.filter(({ block }) => !isSecondaryAction(block) || menuActions.value.length === 0))
</script>

<style scoped>
.plugin-header {
  animation: plugin-header-in 0.45s var(--ease-out) both;
}

.plugin-header-bar::before {
  content: "";
  position: absolute;
  inset: 0 0 auto;
  height: 2px;
  background: var(--gradient-brand);
  opacity: 0.85;
}

.plugin-header-bar::after {
  content: "";
  position: absolute;
  inset: 0 0 auto;
  height: 2.5rem;
  background: var(--gradient-brand);
  opacity: 0.06;
  pointer-events: none;
  mask-image: linear-gradient(to bottom, black, transparent);
}

.plugin-header-message {
  animation: plugin-header-in 0.3s var(--ease-out) both;
}

@keyframes plugin-header-in {
  from {
    opacity: 0;
    transform: translateY(6px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-header,
  .plugin-header-message {
    animation: none;
  }
}
</style>
