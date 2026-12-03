<script setup lang="ts">
/**
 * A labelled value, written in the view or read from a GET route, formatted with the operator's locale
 * and shown as text in a tile. A failed read shows the API's sentence in place of the value, so one failing block
 * never hides the rest of the page. `format: badge` draws the word as a badge in the tile, in the tone of the first
 * `toneWhen` rule that holds for the source reply (neutral when none does).
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import UiBadge from '@/components/ui/UiBadge.vue'
import UiStatTile from '@/components/ui/UiStatTile.vue'
import { usePluginSource } from '@/composables/usePluginView'
import { formatPluginValue, pluginRuleTone, pluginUiTone, readPluginField } from '@/lib/pluginView'
import { PluginValueFormat } from '@/types/pluginview'
import type { PluginSource, PluginStatBlock } from '@/types/pluginview'
import type { UiTone } from '@/utils/ui/tone'

/** Props for PluginStatBlock. */
const props = defineProps<{
  /** The block. */
  block: PluginStatBlock
}>()

/** The operator's locale. */
const { locale } = useI18n()

/** The whole reply of the source route is read once, so the tone rules can compare any of its fields. */
const replySource = computed<PluginSource | undefined>(() => (props.block.source ? { route: props.block.source.route } : undefined))

/** The source reply, when the block names one. */
const { value: reply, loading, error } = usePluginSource(() => replySource.value, () => props.block.id)

/** The value as text. */
const formatted = computed<string>(() =>
  formatPluginValue(
    props.block.source ? readPluginField(reply.value, props.block.source.field) : props.block.value,
    props.block.format,
    locale.value,
  ))

/** Whether the value is drawn as a badge: asked for by the view and read without a failure. */
const badge = computed<boolean>(() => props.block.format === PluginValueFormat.Badge && !error.value)

/** The badge tone: the first tone rule that holds for the reply, neutral otherwise. */
const tone = computed<UiTone>(() => pluginUiTone(pluginRuleTone(props.block.toneWhen, reply.value)))
</script>

<template>
  <!-- The tile keeps its place while the source is read. A status word is drawn as a badge in the tile; a failed read still shows the sentence as a plain value. -->
  <UiStatTile :label="block.label" :value="error || formatted" :loading="loading" data-testid="plugin-stat">
    <template v-if="badge" #value>
      <UiBadge :tone="tone" data-testid="plugin-stat-badge">{{ formatted }}</UiBadge>
    </template>
  </UiStatTile>
</template>
