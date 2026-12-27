<template>
  <UiStack gap="xs" :align="inMenu ? 'stretch' : 'start'" data-testid="plugin-action">
    <UiButton
      v-if="inMenu"
      variant="ghost"
      size="sm"
      role="menuitem"
      full-width
      :loading="running"
      :disabled="running || body === null"
      :class="['!justify-start !whitespace-normal !text-left', block.style === PluginBlockTone.Danger ? '!text-rd-bad' : '']"
      data-testid="plugin-action-button"
      @click="start"
    >
      {{ label }}
    </UiButton>
    <UiBrandButton
      v-else-if="emphasized"
      :loading="running"
      :disabled="body === null"
      class="plugin-action-brand"
      data-testid="plugin-action-button"
      @click="start"
    >
      {{ label }}
    </UiBrandButton>
    <UiButton
      v-else
      :variant="variant"
      size="sm"
      :loading="running"
      :disabled="running || body === null"
      class="transition duration-base ease-out hover:-translate-y-0.5 hover:shadow-[var(--rd-shadow-2)] motion-reduce:hover:translate-y-0"
      data-testid="plugin-action-button"
      @click="start"
    >
      {{ label }}
    </UiButton>
    <UiText v-if="message && !outlet" :key="message" size="xs" :tone="failed ? 'danger' : 'success'" class="plugin-action-message" data-testid="plugin-action-message">{{ message }}</UiText>
    <UiConfirmDialog
      v-if="block.confirm"
      :open="confirming"
      :title="block.confirm"
      :variant="confirmVariant"
      :loading="running"
      @confirm="run"
      @cancel="confirming = false"
    />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginActionBlock. A button that calls one of the plugin's routes, named by `{ method, path }`: after the
 * confirmation the view asks for, if any; then it reads the named blocks again, opens the named page, and shows
 * the sentence the plugin answered with (`message` of the reply), or the refusal's sentence from the store. A
 * `followUp` then keeps reading the named blocks until the work the call started has ended (`usePluginFollowUp`).
 *
 * With a `repeatUntil` one click makes the call again until its reply says the work is over (`usePluginRepeatedCall`): the
 * button stays busy, the sentence of each answer is shown as the progress, and the blocks are read again and the page is
 * opened once, at the end. A refusal part way reads the blocks again too, since the steps before it are done.
 *
 * Who may call the route is decided by the server on the call; a refusal is shown like any other failure. A
 * standalone action shows its sentence under its button; inside a header it hands the sentence to the header's
 * outlet instead, so the sentence never grows one button's column and the row of buttons stays aligned. A `labelSource`
 * lets the label follow data (a version number); `label` stands until it is read and whenever it is empty.
 *
 * A `bodySource` builds the call's body from data the page read, in the same read as the label, so the button sends the
 * value on its label; it stays disabled while a member is missing. A result card's `body` is written by the plugin. Either
 * way the body is fixed at the click, so a refresh under an open confirmation cannot change what was asked, and a refused
 * call reads the data again, since what it carried may be what moved.
 *
 * In a compact header (the top line of a workspace page) the primary action is the page's one decisive action and is drawn
 * as the brand button (`UiBrandButton`); everywhere else it is the kit button of its style.
 *
 * An `openUrlFrom` opens a blank tab in the click itself, reads that field of the reply, and sends the tab to it when it
 * passes the plugin's allowed origins; a failed call or a refused address closes the tab and shows an error.
 *
 * Inside a PluginActionMenu the action is a row of the menu, which it tells that it is there and whether its call runs.
 *
 * The button keeps its own width: a column of blocks does not stretch it across the page.
 *
 * The button lifts under the pointer; the brand button carries a soft brand glow. The answered sentence fades in under
 * it. Motion is off for readers who ask for less.
 */
import { usePluginActionMenuItem } from '~/composables/usePluginActionMenu'
import { usePluginRepeatedCall } from '~/composables/usePluginRepeatedCall'
import { usePluginActionMessageOutlet, usePluginFollowUp, usePluginSource, usePluginView } from '~/composables/usePluginView'
import type { PluginActionBlock, PluginActionBodyValue, PluginSource } from '~/types/pluginblock'
import { PluginBlockTone } from '~/types/pluginblocktone'
import type { PluginCallResult } from '~/types/plugincallresult'
import { UiConfirmVariant } from '~/utils/ui/enums'
import { PLUGIN_COMPACT_HEADER_KEY } from '~/components/plugin/compactHeader'
import { openBlankTab, pluginActionBody, pluginButtonVariant, pluginOpenUrlTarget, readPluginField } from '~/utils/plugins'

/** Props of PluginActionBlock. */
interface Props {
  /** The block. */
  block: PluginActionBlock
}

/** The props. */
const props = defineProps<Props>()

/** The view's context: values, refresh and navigation. */
const context = usePluginView()
/** Translates the sentences this block owns. */
const { t } = useI18n()
/** Makes the call, again and again when the view asks for it. */
const call = usePluginRepeatedCall()
/** Starts the follow-up refresh; the view ends it when the page is left, not when this block hides. */
const followUp = usePluginFollowUp(() => props.block.id)
/** The header's message line, when the action sits in one; null for a standalone action. */
const outlet = usePluginActionMessageOutlet()

/** Whether the confirmation is open. */
const confirming = ref(false)
/** True while the call runs. */
const running = ref(false)
/** Whether the action is a row of a menu. */
const inMenu = usePluginActionMenuItem(running)
/** The sentence shown under the button; empty when there is none. */
const message = ref('')
/** Whether the last call failed. */
const failed = ref(false)

/** The body fixed at the click; the call sends this one. */
let sending: Record<string, PluginActionBodyValue> = {}

/** The one read behind the button: the whole reply with a body source, whose label comes from the same reply, else the label's field. */
const source = (): PluginSource | undefined =>
  props.block.bodySource ? { route: props.block.bodySource.route } : props.block.labelSource

/** The value read. */
const { value: read, reload } = usePluginSource(source, () => props.block.id)

/** The label read, when the view names a source for it. */
const labelRead = computed(() => (props.block.bodySource && props.block.labelSource ? readPluginField(read.value, props.block.labelSource.field) : read.value))

/** The button's text. */
const label = computed(() => (props.block.labelSource && typeof labelRead.value === 'string' && labelRead.value !== '' ? labelRead.value : props.block.label))

/** The body the call would send now; null while a member the view asks for has not been read. */
const body = computed(() => (props.block.bodySource ? pluginActionBody(props.block.bodySource, read.value) : props.block.body ?? {}))

/** The button's variant. */
const variant = computed(() => pluginButtonVariant(props.block.style))

/** Whether the action sits in a compact header, which PluginHeaderBlock provides. */
const inCompactHeader = inject(PLUGIN_COMPACT_HEADER_KEY, false)

/** Whether the action is drawn as the brand button: the primary action of a compact header. */
const emphasized = computed(() => inCompactHeader && props.block.style === PluginBlockTone.Primary)

/** The confirmation's look: a destructive action is asked as one. */
const confirmVariant = computed(() =>
  props.block.style === PluginBlockTone.Danger ? UiConfirmVariant.Danger : UiConfirmVariant.Warning)

/**
 * Calls the route, after the confirmation when the view asks for one.
 *
 * @returns Nothing.
 */
const start = (): void => {
  if (body.value === null) {
    return
  }
  sending = body.value
  if (props.block.confirm) {
    confirming.value = true
    return
  }
  void run()
}

/**
 * The sentence the plugin answered with.
 *
 * @param data - The reply.
 * @returns The sentence; empty when there is none.
 */
const sentenceOf = (data: unknown): string => {
  const answered = readPluginField(data, 'message')
  return typeof answered === 'string' ? answered : ''
}

/**
 * Shows the answer of one step while the next one is on its way.
 *
 * @param result - The answer.
 * @returns Nothing.
 */
const showStep = (result: PluginCallResult): void => {
  confirming.value = false
  failed.value = false
  message.value = sentenceOf(result.data)
  outlet?.({ text: message.value, failed: false })
}

/**
 * Calls the route and applies what the view asks for after a success.
 *
 * @returns Resolves when the call has ended.
 */
const run = async (): Promise<void> => {
  if (running.value) {
    return
  }
  // The tab opens before the call is awaited: only the click itself may open one.
  const openUrlFrom = props.block.openUrlFrom
  const tab = openUrlFrom ? openBlankTab() : null
  if (openUrlFrom && tab === null) {
    confirming.value = false
    failed.value = true
    message.value = t('plugins.openUrlBlocked')
    outlet?.({ text: message.value, failed: true })
    return
  }
  running.value = true
  const { result, finished, calls } = await call(props.block.route, sending, props.block.repeatUntil, showStep)
  running.value = false
  confirming.value = false
  const target = tab && result.ok && openUrlFrom ? pluginOpenUrlTarget(result.data, openUrlFrom, context.externalOrigins) : null
  if (tab) {
    if (target) {
      tab.location.href = target.href
    } else {
      tab.close()
    }
  }
  const refused = result.ok && openUrlFrom !== undefined && target === null
  failed.value = !result.ok || refused
  if (refused) {
    message.value = t('plugins.openUrlRefused')
  } else {
    message.value = result.ok ? sentenceOf(result.data) : result.error
  }
  const sentence = message.value
  const takeBack = outlet?.({ text: sentence, failed: failed.value })
  if (result.ok) {
    context.refresh(props.block.refresh ?? [])
    // The sentence tells what is going on ("being published"); once the work has ended, the blocks show the result and
    // the sentence would only say the work is still running.
    followUp(finished ? props.block.followUp : undefined, () => {
      takeBack?.()
      if (message.value === sentence) {
        message.value = ''
      }
    })
    if (props.block.navigate && finished) {
      context.open(props.block.navigate, result.data)
    }
  } else if (!result.unavailable && (props.block.bodySource || props.block.body || calls > 1)) {
    context.refresh(props.block.refresh ?? [])
    if (props.block.bodySource && !props.block.refresh?.includes(props.block.id ?? '')) {
      void reload()
    }
  }
}
</script>

<style scoped>
.plugin-action-brand {
  transition: transform var(--duration-base, 0.2s) var(--ease-out), box-shadow var(--duration-base, 0.2s) var(--ease-out);
}

.plugin-action-brand:not(:disabled):hover {
  transform: translateY(-2px);
  box-shadow: 0 8px 24px -8px color-mix(in srgb, var(--rd-primary) 55%, transparent);
}

.plugin-action-message {
  animation: plugin-action-in 0.3s var(--ease-out) both;
}

@keyframes plugin-action-in {
  from {
    opacity: 0;
    transform: translateY(-4px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-action-message {
    animation: none;
  }

  .plugin-action-brand:not(:disabled):hover {
    transform: none;
  }
}
</style>
