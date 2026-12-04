<script setup lang="ts">
/**
 * What the page shows from the first paint until the router has settled where it is going.
 *
 * On a hard load the router first asks the server who is signed in (and how the deployment signs people in) before it can say
 * whether the visitor gets the panel or the sign-in screen, so no screen can be drawn yet. Without this the page stays
 * blank for as long as those requests take; this is the kit's busy ring, centred, with the shared "Loading" label, so the
 * page answers at once and the screen that follows replaces it. `RoutedView` draws it only while that first navigation is
 * running; a failure ends it with the load error, never with a spinner that spins on.
 *
 * A slow link (a lossy VPN path that drops packets and leaves a connection to retry) can hold those first answers for many
 * seconds. After {@link SLOW_NOTICE_MS} the ring is joined by a line saying the server is slow and a Reload button, so the
 * wait is never a silent spinner: the session probe keeps retrying on its own meanwhile.
 */
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import UiButton from '@/components/ui/UiButton.vue'
import UiLoader from '@/components/ui/UiLoader.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { UiActionKind } from '@/utils/ui/actions'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiAlignItems, UiGap, UiJustify } from '@/utils/ui/layout'
import { UiSize } from '@/utils/ui/size'

/** How long the ring spins alone before the page says the server is slow. */
const SLOW_NOTICE_MS = 5000

/** Translation function. */
const { t } = useI18n()

/** True once the first answers have taken longer than {@link SLOW_NOTICE_MS}. */
const slow = ref<boolean>(false)

/** The pending timer that turns {@link slow} on; cleared when the page leaves first. */
let slowTimer: ReturnType<typeof setTimeout> | undefined

onMounted(() => {
  slowTimer = setTimeout(() => {
    slow.value = true
  }, SLOW_NOTICE_MS)
})

onBeforeUnmount(() => {
  clearTimeout(slowTimer)
})

/** Reloads the page, the visitor's own way out of a wait they no longer want. */
const reload = (): void => {
  window.location.reload()
}
</script>

<template>
  <UiStack class="min-h-dvh px-4" :gap="UiGap.Md" :align="UiAlignItems.Center" :justify="UiJustify.Center" data-testid="page-loading">
    <UiLoader :size="UiSize.Md" show-label />
    <template v-if="slow">
      <UiText class="max-w-md text-center" role="status" data-testid="page-loading-slow">
        {{ t('layout.pageLoadingSlow') }}
      </UiText>
      <UiButton :action="UiActionKind.Refresh" :variant="UiButtonVariant.Secondary" data-testid="page-loading-reload" @click="reload">
        {{ t('layout.reload') }}
      </UiButton>
    </template>
  </UiStack>
</template>
