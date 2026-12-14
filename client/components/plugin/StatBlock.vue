<template>
  <!-- While the value is read, a ghost tile with the same shape stands in its place. -->
  <UiCard v-if="loading" padding="md" aria-hidden="true" data-testid="plugin-stat-loading">
    <UiSkeleton shape="line" class="w-1/3" />
    <UiSkeleton shape="block" class="mt-3 h-7 w-1/2" />
  </UiCard>
  <!-- A status word is drawn as a badge in the tile; a failed read still shows the sentence as a plain value. -->
  <UiStatTile
    v-else
    :label="block.label"
    :value="error || formatted"
    :class="['plugin-stat relative overflow-hidden transition duration-base ease-out hover:-translate-y-0.5 hover:shadow-[var(--rd-shadow-2)]', error ? 'plugin-stat-failed' : '']"
    data-testid="plugin-stat"
  >
    <template v-if="badge" #value>
      <UiBadge :size="UiSize.Sm" :variant="tone" class="plugin-stat-badge" data-testid="plugin-stat-badge">{{ formatted }}</UiBadge>
    </template>
  </UiStatTile>
</template>

<script setup lang="ts">
/**
 * PluginStatBlock: a labelled value, written in the view or read from a GET route, formatted with the host's
 * locale formatters and shown as text in a tile. A failed read shows the store's sentence (the API's `detail`) in place of
 * the value, so one failing block never hides the rest of the page. `format: badge` draws the word as a badge, in the
 * tone of the first `toneWhen` rule that holds for the source reply (neutral when none does).
 *
 * The tile rises into place with a thin brand line along its top edge and lifts under the pointer; a badge pops in. While
 * the value is read a ghost tile of the same shape shimmers; a failed read turns the top line red.
 */
import { UiSize } from '~/utils/ui/enums'
import { usePluginSource } from '~/composables/usePluginView'
import type { PluginSource, PluginStatBlock } from '~/types/pluginblock'
import { PluginValueFormat } from '~/types/pluginvalueformat'
import { formatPluginValue, pluginRuleTone, pluginUiTone, readPluginField } from '~/utils/plugins'

/** Props of PluginStatBlock. */
interface Props {
  /** The block. */
  block: PluginStatBlock
}

/** The props. */
const props = defineProps<Props>()

/** The reader's locale. */
const { locale } = useI18n()

/** The whole reply of the source route is read once, so the tone rules can compare any of its fields. */
const replySource = computed<PluginSource | undefined>(() => (props.block.source ? { route: props.block.source.route } : undefined))

/** The source reply, when the block names one. */
const { value: reply, loading, error } = usePluginSource(() => replySource.value, () => props.block.id)

/** The value as text. */
const formatted = computed(() =>
  formatPluginValue(
    props.block.source ? readPluginField(reply.value, props.block.source.field) : props.block.value,
    props.block.format,
    locale.value,
  ))

/** Whether the value is drawn as a badge: asked for by the view, read without a failure and not empty. */
const badge = computed(() => props.block.format === PluginValueFormat.Badge && !error.value && formatted.value !== '')

/** The badge tone: the first tone rule that holds for the reply, neutral otherwise. */
const tone = computed(() => pluginUiTone(pluginRuleTone(props.block.toneWhen, reply.value)))
</script>

<style scoped>
.plugin-stat {
  animation: plugin-stat-in 0.5s var(--ease-out) both;
}

.plugin-stat::before {
  content: "";
  position: absolute;
  inset: 0 0 auto;
  height: 2px;
  background: var(--gradient-brand);
  opacity: 0.85;
}

.plugin-stat-failed::before {
  background: var(--rd-bad);
}

.plugin-stat-badge {
  animation: plugin-stat-pop 0.45s var(--ease-spring) 0.15s both;
}

@keyframes plugin-stat-in {
  from {
    opacity: 0;
    transform: translateY(8px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@keyframes plugin-stat-pop {
  from {
    opacity: 0;
    transform: scale(0.8);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-stat,
  .plugin-stat-badge {
    animation: none;
  }
}
</style>
