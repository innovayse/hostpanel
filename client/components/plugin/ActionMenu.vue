<template>
  <UiPopover v-show="hasItems" v-model="open" keep-mounted panel-class="w-64" data-testid="plugin-action-menu">
    <template #trigger="{ toggle }">
      <UiIconButton
        :icon="running ? LoaderCircle : MoreHorizontal"
        :label="$t('common.actions')"
        :class="running ? '[&>svg]:animate-spin motion-reduce:[&>svg]:animate-none' : ''"
        aria-haspopup="menu"
        :aria-expanded="open"
        :aria-busy="running"
        testid="plugin-action-menu-trigger"
        @click="toggle"
      />
    </template>
    <!-- A press on a row closes the menu; the row stays mounted, so its question and its call go on. -->
    <UiStack :gap="UiGap.None" data-testid="plugin-action-menu-items" @click="open = false">
      <PluginBlock v-for="(action, position) in actions" :key="`${action.id ?? action.kind}:${position}`" :block="action" />
    </UiStack>
  </UiPopover>
</template>

<script setup lang="ts">
/**
 * PluginActionMenu: the "..." menu that holds a row's secondary actions, so a narrow bar keeps one line and its one
 * decisive button stands out. Each action is the same PluginActionBlock as anywhere else, drawn as a menu row: its
 * condition, confirmation, follow-up and new tab work as they do on a button.
 *
 * The rows stay mounted while the menu is closed: a hidden action reads its condition again at the next refresh, and one
 * whose call runs shows it as a spinner on the trigger. The trigger hides while no action shows.
 *
 * What an action answers goes to the header above when there is one; elsewhere the menu hands it on as `message`, since a
 * sentence inside a closed menu would be read by nobody.
 */
import { LoaderCircle, MoreHorizontal } from 'lucide-vue-next'
import { providePluginActionMenu } from '~/composables/usePluginActionMenu'
import { providePluginActionMessages, usePluginActionMessageOutlet } from '~/composables/usePluginView'
import type { PluginActionMessage } from '~/composables/usePluginView'
import type { PluginActionBlock } from '~/types/pluginblock'
import { UiGap } from '~/utils/ui/enums'

/** Props of PluginActionMenu. */
interface Props {
  /** The actions, in menu order. */
  actions: readonly PluginActionBlock[]
}

/** The props, read in the template. */
defineProps<Props>()

/** The events of PluginActionMenu. */
const emit = defineEmits<{
  /** An action answered a sentence and nothing above shows it; null takes the last one back. */
  message: [message: PluginActionMessage | null]
}>()

/** Whether the menu is open. */
const open = ref(false)

/** Whether any action shows, and whether one of them runs. */
const { hasItems, running } = providePluginActionMenu()

if (!usePluginActionMessageOutlet()) {
  watch(providePluginActionMessages(), message => emit('message', message))
}
</script>
