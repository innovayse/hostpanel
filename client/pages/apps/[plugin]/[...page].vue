<template>
  <UiStack :gap="workspace ? 'sm' : 'lg'" :class="workspace ? 'flex-1 p-3 md:min-h-0' : ''" data-testid="plugin-page">
    <!-- While the page is read, a ghost of a workspace: a slim bar, then a conversation beside a framed preview. -->
    <UiStack v-if="store.pageLoading" :gap="workspace ? 'sm' : 'md'" class="flex-1" aria-hidden="true" data-testid="plugin-page-loading">
      <UiSkeleton shape="block" class="h-16 rounded-[var(--rd-r-lg)]" />
      <UiBlock class="grid flex-1 gap-4 md:grid-cols-[minmax(340px,420px)_minmax(0,1fr)]">
        <UiCard padding="sm" class="flex min-h-80 flex-col gap-3">
          <UiSkeleton shape="block" class="ml-auto h-10 w-3/5 rounded-card" />
          <UiBlock class="flex gap-2.5">
            <UiSkeleton shape="block" class="size-8 shrink-0 rounded-control" />
            <UiSkeleton shape="block" class="h-20 w-4/5 rounded-card" />
          </UiBlock>
          <UiSkeleton shape="block" class="mt-auto h-24 rounded-[var(--rd-r-lg)]" />
        </UiCard>
        <UiSkeleton shape="block" class="hidden min-h-80 rounded-[var(--rd-r-lg)] md:block" />
      </UiBlock>
    </UiStack>

    <UiCard v-else-if="store.pageNotFound" tone="bare" padding="none" class="plugin-page-state border-dashed border-rd-line-strong bg-rd-surface" data-testid="plugin-page-not-found">
      <UiEmptyState :icon="SearchX" :title="store.pageError" :description="$t('rdPlugins.pageNotFoundHint')">
        <UiButton variant="outline" size="sm" icon="mdi:arrow-left" :to="backTarget" data-testid="plugin-page-not-found-back">{{ $t('plugins.workspaceBack') }}</UiButton>
      </UiEmptyState>
    </UiCard>

    <!-- Any other failed read: the API's sentence and a way to read again. -->
    <UiCard v-else-if="!store.page" tone="bare" padding="none" class="plugin-page-state flex flex-col items-center gap-4 border-rd-bad/30 bg-rd-surface px-4 py-8 text-center sm:px-6 sm:py-12" data-testid="plugin-page-error">
      <UiBlock as="span" class="grid size-14 place-items-center rounded-full bg-rd-bad/12 text-rd-bad" aria-hidden="true">
        <AlertCircle :size="26" :stroke-width="1.75" />
      </UiBlock>
      <UiText size="sm" class="max-w-[75ch] text-rd-text" role="alert">{{ store.pageError }}</UiText>
      <UiButton variant="outline" size="sm" icon="mdi:refresh" class="shrink-0" data-testid="plugin-page-retry" @click="refresh()">
        {{ $t('common.retry') }}
      </UiButton>
    </UiCard>

    <UiBackLink v-if="store.page && workspace && !headerHoldsBack" :to="backTarget" :label="$t('plugins.workspaceBack')" compact testid="plugin-page-back" />

    <PluginView
      v-if="store.page"
      :key="route.fullPath"
      :plugin-id="store.page.pluginId"
      :view="store.page.view"
      :external-origins="store.page.externalOrigins"
      :frame-origins="store.page.frameOrigins"
      :icon-version="store.page.iconVersion"
      :class="['plugin-page-view', workspace ? 'flex-1 md:min-h-0' : '']"
      :values="store.pageValues"
      :workspace="workspace"
    />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * A page a plugin adds to the client area, `/apps/<plugin>/<path>`: the API matches the address after the
 * plugin id against the plugin's page templates (`/sites/{siteId}`) and answers the page's view document in the
 * reader's language, which the host's own components render block by block; the parameter values read from the
 * address fill the `{param}` segments of the routes its blocks call. In the client area the portal renders in the
 * browser only (`ssr: false` in `nuxt.config.ts`), like every client page, so the read runs there. A page declaring the
 * workspace layout fills the area the client layout leaves it, with a slim link back to its service.
 *
 * While the page is read a ghost of the workspace shimmers in its place; a page that does not exist is a dashed empty
 * state with the way back, and any other failed read a red panel with the sentence and a retry. The view fades in.
 */
import { AlertCircle, SearchX } from 'lucide-vue-next'
import { CLIENT_DASHBOARD_PATH, CLIENT_SERVICES_PATH } from '~/constants/clientRoutes'
import { providePluginBackLink } from '~/composables/usePluginView'
import { usePluginsStore } from '~/stores/plugins'
import { PluginBlockKind } from '~/types/pluginblockkind'
import { PluginPageLayout } from '~/types/pluginpagelayout'

definePageMeta({ layout: 'client', middleware: 'client-auth' })

/** The current route: the plugin and the page path. */
const route = useRoute()
/** The reader's locale; the page is read again in a new language. */
const { locale } = useI18n()
/** The plugin store, which reads the page. */
const store = usePluginsStore()

/** The plugin id in the route. */
const pluginId = computed(() => String(route.params.plugin))

/** The decoded address segments after the plugin id. */
const segments = computed<string[]>(() => {
  const raw = route.params.page
  return (Array.isArray(raw) ? raw.map(String) : [String(raw ?? '')]).filter(segment => segment !== '')
})

/** Whether the page on screen declares the workspace layout; anything unknown reads as standard. */
const workspace = computed(() => store.page?.layout === PluginPageLayout.Workspace)

/** Keeps the slim link in the reader's language. */
const localePath = useLocalePath()

/** The reader's translator, for the slim link's text. */
const { t } = useI18n()

/** Where the slim link goes: the service a `{serviceId}` page belongs to, otherwise the client area's start. */
const backTarget = computed(() => {
  const serviceId = store.page?.path.includes('{serviceId}') ? store.pageValues.serviceId : undefined
  return localePath(serviceId ? `${CLIENT_SERVICES_PATH}/${encodeURIComponent(serviceId)}` : CLIENT_DASHBOARD_PATH)
})

/** Whether the view opens with a compact header, which draws the slim link on its own line. */
const headerHoldsBack = computed(() => {
  const first = store.page?.view.blocks[0]
  return first?.kind === PluginBlockKind.Header && first.compact === true
})

providePluginBackLink(computed(() => (workspace.value ? { to: backTarget.value, label: t('plugins.workspaceBack') } : null)))

/** Reads the page again, for the retry button. The outcome is in the store; the handler answers `true` once the read
 * ended, because Nuxt treats an `undefined` answer as no data and would warn on every read. */
const { refresh } = await useAsyncData(
  () => `client-plugin-page-${pluginId.value}-${segments.value.join('/')}`,
  async (): Promise<boolean> => {
    await store.loadPage(pluginId.value, segments.value)
    return true
  },
  { watch: [locale] },
)

useHead(() => ({ title: store.page?.title }))
</script>

<style scoped>
.plugin-page-view,
.plugin-page-state {
  animation: rd-rise 0.45s var(--ease-out) both;
}

@media (prefers-reduced-motion: reduce) {
  .plugin-page-view,
  .plugin-page-state {
    animation: none;
  }
}
</style>
