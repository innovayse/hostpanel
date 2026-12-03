<template>
  <UiSkeleton v-if="loading" shape="block" class="h-20" />
  <!-- A status word is drawn as a badge in the tile; a failed read still shows the sentence as a plain value. -->
  <UiStatTile v-else :label="block.label" :value="error || formatted" data-testid="plugin-stat">
    <template v-if="badge" #value>
      <UiBadge :size="UiSize.Sm" :variant="tone" data-testid="plugin-stat-badge">{{ formatted }}</UiBadge>
    </template>
  </UiStatTile>
</template>

<script setup lang="ts">
/**
 * PluginStatBlock: a labelled value, written in the view or read from a GET route, formatted with the host's
 * locale formatters and shown as text in a tile. A failed read shows the store's sentence (the API's `detail`) in place of
 * the value, so one failing block never hides the rest of the page. `format: badge` draws the word as a badge, in the
 * tone of the first `toneWhen` rule that holds for the source reply (neutral when none does).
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
