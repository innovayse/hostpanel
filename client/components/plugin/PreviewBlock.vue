<template>
  <UiStack ref="root" gap="sm" :class="['flex-1 md:min-h-0', fullscreen ? 'h-full bg-rd-bg p-2 sm:p-3' : '']" data-testid="plugin-preview">
    <UiText v-if="block.title" :as="UiTextTag.P" weight="semibold" data-testid="plugin-preview-title">{{ block.title }}</UiText>
    <UiStack direction="row" gap="xs" align="center" wrap class="rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface p-1.5 shadow-[var(--rd-shadow-1)]" data-testid="plugin-preview-bar">
      <UiSegmentedControl
        v-if="groupOptions.length > 1 && fullscreen"
        :model-value="groupId"
        :options="groupOptions"
        :label="$t('plugins.previewGroup')"
        size="sm"
        class="max-sm:grow"
        testid="plugin-preview-group-row"
        @update:model-value="chooseGroup"
      />
      <UiChoiceMenu
        v-else-if="groupOptions.length > 1"
        :model-value="groupId"
        :options="groupOptions"
        :label="$t('plugins.previewGroup')"
        show-label
        testid="plugin-preview-group"
        @update:model-value="chooseGroup"
      />
      <!-- Beside the group's menu a phone has no room for the switch, whose names may be long, so there the source is a menu too. -->
      <UiChoiceMenu
        v-if="twoMenus"
        :model-value="sourceId"
        :options="sourceOptions"
        :label="$t('plugins.previewSource')"
        show-label
        class="min-w-24 flex-1 sm:hidden"
        testid="plugin-preview-source-menu"
        @update:model-value="chooseSource"
      />
      <UiSegmentedControl
        v-if="offered.length > 1"
        :model-value="sourceId"
        :options="sourceOptions"
        :label="$t('plugins.previewSource')"
        size="sm"
        :class="twoMenus ? 'max-sm:hidden' : 'max-sm:grow'"
        testid="plugin-preview-source"
        @update:model-value="chooseSource"
      />
      <UiAddressBar
        v-if="address"
        :address="shownAddress"
        :secure="secureAddress"
        :label="$t('plugins.previewAddress')"
        class="max-lg:hidden"
        data-testid="plugin-preview-address"
      />
      <!-- One group, so on a tablet's bar the buttons go to the next row together. On a phone they stand in the bar itself: one button closes the first row and the select button takes a row of its own. -->
      <UiStack direction="row" gap="xs" align="center" wrap class="ml-auto max-sm:contents" data-testid="plugin-preview-tools">
        <UiButton
          v-if="canSelect"
          :variant="selection?.active.value ? UiButtonVariant.Primary : UiButtonVariant.Ghost"
          size="sm"
          icon="mdi:cursor-default-click-outline"
          :class="['max-sm:order-last max-sm:w-full', selection?.active.value ? 'shadow-glow-primary' : '']"
          :aria-pressed="selection?.active.value"
          data-testid="plugin-preview-select"
          @click="toggleMode"
        >{{ selection?.active.value ? $t('plugins.previewSelectDone') : $t('plugins.previewSelect') }}</UiButton>
        <!-- Full screen shows only this block: a menu opens on the page outside it, so there the screens stand side by side. -->
        <UiSegmentedControl
          v-if="fullscreen"
          v-model="size"
          :options="sizeOptions"
          :label="$t('plugins.previewSize')"
          size="sm"
          class="max-sm:hidden"
          testid="plugin-preview-size-row"
        />
        <UiChoiceMenu
          v-else
          v-model="size"
          :options="sizeOptions"
          :label="$t('plugins.previewSize')"
          class="max-sm:hidden"
          testid="plugin-preview-size"
        />
        <UiButton
          v-if="canOpen && address"
          :variant="UiButtonVariant.Bare"
          :href="address"
          target="_blank"
          rel="noopener noreferrer"
          :hint="$t('plugins.previewOpen')"
          class="size-11 shrink-0 max-sm:ml-auto border border-rd-line bg-rd-surface-2 text-rd-muted hover:border-rd-accent-edge hover:text-rd-text sm:size-9"
          data-testid="plugin-preview-open"
        >
          <ExternalLink :size="18" :stroke-width="2" aria-hidden="true" />
        </UiButton>
        <UiIconButton
          v-if="fullscreen || (showFrame && fullscreenSupported)"
          :icon="fullscreen ? Minimize2 : Maximize2"
          :label="fullscreen ? $t('rdPlugins.previewFullscreenExit') : $t('rdPlugins.previewFullscreen')"
          :class="canOpen ? (fullscreen ? '' : 'max-sm:hidden') : 'max-sm:ml-auto'"
          testid="plugin-preview-fullscreen"
          @click="toggleFullscreen"
        />
      </UiStack>
    </UiStack>
    <UiText v-if="canSelect && selection?.active.value" size="sm" role="status" class="flex animate-rise items-center gap-2 rounded-control border border-rd-accent/30 bg-rd-accent/5 px-3 py-2 text-rd-accent" data-testid="plugin-preview-select-hint">
      <MousePointer2 :size="14" class="shrink-0" aria-hidden="true" />{{ $t('plugins.previewSelectHint') }}
    </UiText>
    <!-- A page the reader works in has its own buttons everywhere, so its note stands above the frame and covers none of them. -->
    <UiText v-if="showFrame && noteText && interactive" size="sm" role="status" class="flex animate-rise items-center gap-2 rounded-control border border-rd-line bg-rd-surface px-3 py-2 text-rd-muted" data-testid="plugin-preview-note">
      <Info :size="14" class="shrink-0" aria-hidden="true" />{{ noteText }}
    </UiText>
    <UiDeviceStage data-testid="plugin-preview-canvas">
      <UiDeviceFrame
        v-if="showFrame && address"
        :class="[DEVICE_CLASSES[size] ?? DEVICE_CLASSES[PluginPreviewSize.Desktop], selection?.active.value ? 'ring-2 ring-rd-accent ring-offset-4 ring-offset-rd-bg' : '']"
        :data-device="size"
        data-testid="plugin-preview-viewport"
      >
        <UiPreviewFrame ref="frame" :key="frameKey" :src="frameSrc" :title="frameTitle" :interactive="interactive" testid="plugin-preview-frame" />
      </UiDeviceFrame>
      <UiAlert v-else-if="insecureContext" :variant="UiAlertVariant.Warning" class="w-full" data-testid="plugin-preview-insecure">{{ $t('plugins.previewInsecure') }}</UiAlert>
      <!-- While the address is read, a ghost window with a shimmering page stands where the site will be. -->
      <UiCard v-else-if="loading || searching" padding="none" class="flex w-full flex-1 flex-col overflow-hidden" aria-hidden="true" data-testid="plugin-preview-loading">
        <UiBlock class="flex h-7 shrink-0 items-center gap-1.5 border-b border-rd-line bg-rd-surface-2 px-3">
          <UiBlock v-for="dot in DOTS" :key="dot" as="span" class="size-2 rounded-full bg-rd-line-strong" />
        </UiBlock>
        <UiBlock class="flex flex-1 flex-col gap-4 p-4 sm:p-6">
          <UiSkeleton shape="line" class="w-1/4" />
          <UiSkeleton shape="block" class="h-40" />
          <UiBlock class="grid grid-cols-3 gap-4">
            <UiSkeleton v-for="dot in DOTS" :key="dot" shape="block" class="h-24" />
          </UiBlock>
        </UiBlock>
      </UiCard>
      <UiEmptyState v-else :icon="MonitorSmartphone" :title="$t('plugins.previewEmpty')" :description="$t('rdPlugins.previewEmptyHint')" class="my-auto" data-testid="plugin-preview-empty" />
      <!-- What the plugin says about the frame (a build in progress, the version shown) floats over it as a card. -->
      <UiCard v-if="showFrame && noteText && !interactive" :key="noteText" padding="none" class="plugin-preview-note absolute bottom-4 right-4 z-10 flex max-w-xs items-center gap-2.5 py-2 pl-2 pr-3.5 !shadow-[var(--rd-shadow-3)] sm:bottom-8 sm:right-8" role="status" data-testid="plugin-preview-note">
        <UiAssistantMark :icon="pluginIcon" />
        <UiText :as="UiTextTag.Span" size="sm" weight="medium" class="min-w-0">{{ noteText }}</UiText>
      </UiCard>
    </UiDeviceStage>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PluginPreviewBlock: one address read from a route, in a sandboxed frame, with a source switch and a menu of screens. The bar
 * is one line: it shows the address with a lock for https (from a wide screen up; below it the open button beside it does its work), the frame stands in a device window on a dotted stage (`UiDeviceStage`,
 * `UiDeviceFrame`), and its width glides between the desktop, the tablet and the phone step; the tablet is the panel's
 * own in-between step, the view's `size` names only desktop or phone, and the phone is drawn in a thick device bezel.
 * While the address is read a ghost window shimmers in its place; with nothing to show the stage says so. A note floats
 * over the frame as a card signed by the assistant mark, and the frame takes an accent ring while elements are selected.
 *
 * The full screen button gives the whole block the screen, bar and frame together, so the site does not load again and the
 * switches stay at hand; it is offered only where the browser can do it (an iPhone cannot, and has the open button). On a
 * phone the bar keeps one of the two: the open button, or full screen for a page that has none.
 *
 * The frame shows only an address `pluginFrameAddress` admits against the page's `frameOrigins`, and only in a document
 * the panel's server wrote the narrow `frame-src` for this page. A CSP belongs to the document, so a router move here, from
 * another page of the same plugin too, loads the page once in full; the session flag keeps that to one try per page, so a
 * document that never matches shows nothing rather than reloading for ever. Anything refused shows no frame, no link and no sentence about why,
 * with one exception that is no refusal: a browser may hide `Server-Timing` outside a secure context (the standard allows
 * it, Chromium does not), and then over plain http the document's policy cannot be read at all. The frame stays off and a
 * warning says why, since no reload could change it. Where the entry is readable, plain http works like any other address.
 *
 * The first source shows to begin with. While it has no address yet, the first other source that has one shows instead (a
 * site that was built and never published has a preview and nothing live), read again after every refresh, until the reader
 * chooses a source: then theirs stays, empty or not. An address that is refused is not a missing one and never moves the
 * reader to another source.
 *
 * The address of a site does not change when its content does, so a refresh of this block draws a new frame once its
 * read has answered, or, when the view names a `note`, once the note or the release on the preview changed. An address may be
 * good for one use, so none is ever loaded twice: before a new frame the address is read again, and only one that came back
 * the same is drawn anew, with a revision. The sandbox stays as it is. The optional `note` reads
 * an object of sentences by source id, written over the frame, or above it for a page the reader works in; it is text, and
 * only ever beside a frame.
 *
 * Sources may stand in groups, such as the site and its admin, each with a live and a preview address: a menu then chooses
 * the group and the switch beside it the source, and another group opens at its source of the same label.
 *
 * A source marked `interactive` is a page the reader works in, such as the admin of their own site. Its frame keeps the page's own
 * origin, which `pluginFrameAddress` has checked is not the panel's. It is read only when the reader chooses it and never again by a
 * refresh, since its address may be a sign-in link good for one use and a new frame would lose a form being filled in. For the same
 * reason the bar shows its origin alone and offers no open button. A source with `visibleWhen` is in the switch only while the
 * condition holds; when it stops holding the first source shows again.
 *
 * With a `selection` the reader can point at elements in the frame. The panel cannot read an opaque-origin frame, so a small
 * script there reports what was pointed at, and any script in the frame could send the same thing: a message is a claim. It
 * is taken only from this frame's window (`event.source`; the origin is `null` and proves nothing), only in the exact versioned
 * shape, only naming the release the plugin says is on the preview, only on a source the view lets select, and a toggle only
 * while the mode is on. The select button appears only after the frame said it is ready, so a site without the script, the
 * live one above all, offers none. What is then selected is what the plugin's server confirms. Messages to the frame go to
 * target `*`, since an opaque origin cannot be named, so they carry the mode and element ids and nothing else, and only to a
 * frame that said it is ready. The selection is this block's own: another preview on the page neither sees nor clears it, and
 * a preview that declares none holds none, listens to nothing, posts nothing and clears nothing.
 */
import type { ComponentPublicInstance } from 'vue'
import { usePluginSelection } from '~/composables/usePluginSelection'
import { usePluginCondition, usePluginIcon, usePluginRead, usePluginSource, usePluginView } from '~/composables/usePluginView'
import { PLUGIN_SELECTION_MESSAGE_TYPE, PLUGIN_SELECTION_MESSAGE_VERSION } from '~/constants/pluginSelection'
import type { PluginPreviewBlock, PluginSource } from '~/types/pluginblock'
import { PluginPreviewSize } from '~/types/pluginpreviewsize'
import { PluginSelectionEvent } from '~/types/pluginselectionevent'
import { parsePluginSelectionMessage, pluginDocumentLoaded, pluginFrameAddress, pluginFrameRevisionAddress, readPluginField } from '~/utils/plugins'
import { UiAlertVariant, UiButtonVariant, UiTextTag } from '~/utils/ui/enums'
import { useFullscreen } from '@vueuse/core'
import { ExternalLink, Info, Maximize2, Minimize2, Monitor, MonitorSmartphone, MousePointer2, Smartphone, Tablet } from 'lucide-vue-next'

/** Props of PluginPreviewBlock. */
interface Props {
  /** The block. */
  block: PluginPreviewBlock
}

/** The session key of the one full load tried for a page. */
const RELOAD_KEY_PREFIX = 'plugin-frame-reload:'

/** The panel's own in-between screen; the view names only desktop and phone. */
const TABLET = 'tablet'

/** The width step and the frame of each screen, as complete classes so Tailwind emits them. */
const DEVICE_CLASSES: Readonly<Record<string, string>> = {
  [PluginPreviewSize.Desktop]: 'max-w-none',
  [TABLET]: 'max-w-[768px]',
  [PluginPreviewSize.Phone]: 'max-w-[375px] !rounded-[1.75rem] !border-[6px] !border-rd-text',
}

/** The three dots of the ghost window's title bar, as keys. */
const DOTS: readonly number[] = [1, 2, 3]

/** The props. */
const props = defineProps<Props>()

/** The translator of the size switch. */
const { t } = useI18n()
/** The view's context: the frame origins. */
const context = usePluginView()

/** The address of the plugin's own icon, which signs the note; undefined when it ships none. */
const pluginIcon = usePluginIcon()
/** The address of the page on screen, which the document must have been served for. */
const route = useRoute()

/** The view's selections, which this block joins only when it declares one. */
const selections = usePluginSelection()
/** This block's own selection; null when the view declares none for it. */
const selection = props.block.selection ? selections.open() : null
/** The block's root, which takes the full screen. */
const root = ref<ComponentPublicInstance | null>(null)
/** Whether the block has the full screen, whether the browser offers it, and the switch. */
const { isFullscreen: fullscreen, isSupported: fullscreenSupported, toggle: toggleFullscreen } = useFullscreen(root)
/** The frame on screen. */
const frame = ref<{ contentWindow: () => Window | null } | null>(null)
/** Whether the frame on screen said it can select. */
const frameReady = ref(false)

/** The selected source's id; the first to begin with. */
const sourceId = ref(props.block.sources[0]?.id ?? '')
/** Whether the reader chose the source, which then stays whatever it holds. */
const chosen = ref(false)
/** Whether the other sources are being read for an address to show. */
const searching = ref(false)
/** The selected screen: a `PluginPreviewSize`, or the panel's own tablet step. */
const size = ref<string>(props.block.size === PluginPreviewSize.Phone ? PluginPreviewSize.Phone : PluginPreviewSize.Desktop)
/** Whether this document may hold the frame. */
const documentReady = ref(false)
/** Whether an admitted address cannot be framed because this insecure page's browser hides the document's timing entries. */
const insecureContext = ref(false)

/** The selected source. */
const source = computed(() => props.block.sources.find(candidate => candidate.id === sourceId.value))

/** Whether the reader works in the selected source, instead of only looking at it. */
const interactive = computed(() => source.value?.interactive === true)

/**
 * Whether each source is offered, in the order of the view: its condition, read again with this block. A failed read changes
 * nothing, or one lost answer would close a page the reader is filling in.
 */
const sourceShown = props.block.sources.map(candidate =>
  usePluginCondition(() => candidate.visibleWhen, () => (props.block.id ? [props.block.id] : []), true))

/** The sources the switch offers. */
const offered = computed(() => props.block.sources.filter((_, index) => sourceShown[index]?.value === true))

/** The group of the selected source; empty when the view declares no groups. */
const groupId = computed(() => source.value?.group?.id ?? '')

/** The offered sources of the selected group; all of them without groups. */
const groupSources = computed(() => offered.value.filter(candidate => (candidate.group?.id ?? '') === groupId.value))

/** The group menu's options: every group with an offered source, in the order of the view; none without groups. */
const groupOptions = computed(() => {
  const groups = new Map(offered.value.flatMap(({ group }) => (group ? [[group.id, group.label] as const] : [])))
  return [...groups].map(([value, label]) => ({ value, label, testid: `plugin-preview-group-${value}` }))
})

/** The frame's accessible name: the source's label, after its group's when it has one. */
const frameTitle = computed(() => [source.value?.group?.label, source.value?.label].filter(Boolean).join(': '))

/** Whether a phone gets the source as a menu beside the group's; full screen shows only this block, and a menu opens outside it. */
const twoMenus = computed(() => groupOptions.value.length > 1 && offered.value.length > 1 && !fullscreen.value)

/** The source switch's options. */
const sourceOptions = computed(() => groupSources.value.map(candidate => ({
  value: candidate.id,
  label: candidate.label,
  testid: `plugin-preview-source-${candidate.id}`,
})))

/** The options of the screen menu. */
const sizeOptions = computed(() => [
  { value: PluginPreviewSize.Desktop, label: t('plugins.previewDesktop'), icon: Monitor, testid: 'plugin-preview-size-desktop' },
  { value: TABLET, label: t('rdPlugins.previewTablet'), icon: Tablet, testid: 'plugin-preview-size-tablet' },
  { value: PluginPreviewSize.Phone, label: t('plugins.previewPhone'), icon: Smartphone, testid: 'plugin-preview-size-phone' },
])

/**
 * What a source of the switch reads.
 *
 * @param candidate - The source.
 * @returns Its route and field.
 */
const readOf = (candidate: PluginPreviewBlock['sources'][number]): PluginSource =>
  ({ route: candidate.route, ...(candidate.field ? { field: candidate.field } : {}) })

/** Whether the read being started is for a new frame, and so must not take an answer whose address a frame may have used. */
let redrawing = false

/** The selected source's value. */
const { value, loading, error, reload } = usePluginSource(
  () => (source.value ? readOf(source.value) : undefined),
  () => (interactive.value ? undefined : props.block.id),
  () => ({}),
  () => interactive.value || redrawing,
)
/** Reads a source that is not on screen. */
const readSource = usePluginRead()

/** The block's note source: read only when the view names one. */
const { value: notes } = usePluginSource(() => props.block.note, () => props.block.id)

/** The note of the selected source; empty when there is none or it is not text. */
const noteText = computed(() => {
  const note = readPluginField(notes.value, sourceId.value)
  return typeof note === 'string' ? note : ''
})

/** The block's release source: read only when the view lets the reader select. */
const { value: release } = usePluginSource(
  () => (props.block.selection ? { route: props.block.selection.release.route, field: props.block.selection.release.field } : undefined),
  () => props.block.id,
)

/** The release on the preview, as the plugin's server says; empty when unknown. */
const expectedRelease = computed(() => (typeof release.value === 'string' ? release.value : ''))

/** Whether the source on screen is one the view lets select. */
const selectableSource = computed(() => props.block.selection?.sources.includes(sourceId.value) === true)

/** How many times this block has drawn a new frame: bumped by a refresh, a change of the release on the preview and a change of the note. */
const revision = ref(0)
/** The address on screen when a new frame was asked for, until the read that follows has answered; undefined when none was. */
let staleAddress: string | null | undefined

/** The frame's identity: a new value is a new frame, which is what makes the browser load the address again. */
const frameKey = computed(() => `${address.value}#${revision.value}`)

/** The address that may be framed; null when the value is refused. */
const address = computed(() => pluginFrameAddress(value.value, context.frameOrigins, window.location.origin))

/** What the address bar shows: an interactive source's origin alone, since its address may carry a used sign-in token. */
const shownAddress = computed(() => (address.value !== null && interactive.value ? new URL(address.value).origin : address.value ?? ''))

/** What the frame loads: the address, with the revision in its query once drawn again, so the browser's cache cannot show the old page. */
const frameSrc = computed(() => (address.value === null ? '' : pluginFrameRevisionAddress(address.value, revision.value)))

/** Whether the address is served over https, which the address bar marks with a lock. */
const secureAddress = computed(() => address.value?.startsWith('https:') === true)

/** Whether the frame may be drawn. */
const showFrame = computed(() => address.value !== null && documentReady.value)

/** Whether the open button is offered: never for a page the reader works in, whose address may be a used sign-in link. */
const canOpen = computed(() => showFrame.value && address.value !== null && !interactive.value)

/** Whether the select button is offered. */
const canSelect = computed(() => selectableSource.value && showFrame.value && frameReady.value && expectedRelease.value !== '')

/** A `ready` from this frame naming a release other than the one known yet, taken once the read answers with that release. */
let heldReady: unknown = null

/**
 * Takes a `ready` the frame already sent, now that the release it names may be known: a frame says it once, and its script
 * can run before the release is read, which would otherwise leave the select button hidden for good.
 *
 * @returns Nothing.
 */
const takeHeldReady = (): void => {
  if (heldReady !== null && parsePluginSelectionMessage(heldReady, expectedRelease.value)?.event === PluginSelectionEvent.Ready) {
    heldReady = null
    frameReady.value = true
    tellFrame()
  }
}

/**
 * Tells the frame the mode and what is selected.
 *
 * @returns Nothing.
 */
const tellFrame = (): void => {
  if (!selection || !frameReady.value) {
    return
  }
  // '*' because an opaque origin cannot be named as a target; this message holds no secret and no customer data.
  frame.value?.contentWindow()?.postMessage({
    type: PLUGIN_SELECTION_MESSAGE_TYPE,
    version: PLUGIN_SELECTION_MESSAGE_VERSION,
    event: PluginSelectionEvent.State,
    active: selection.active.value,
    selected: selection.chips.value.map(chip => chip.id),
  }, '*')
}

/**
 * Takes one message from a window. Everything failing a check is dropped without a word: the sender may be anything.
 *
 * @param event - The message.
 * @returns Nothing.
 */
const onFrameMessage = (event: MessageEvent): void => {
  const own = frame.value?.contentWindow()
  if (!selection || !props.block.selection || !own || event.source !== own || !selectableSource.value) {
    return
  }
  const message = parsePluginSelectionMessage(event.data, expectedRelease.value)
  if (!message) {
    // Kept only when it is a well-formed `ready` in itself, and one at a time, so a frame cannot grow what the panel holds.
    const claimed = readPluginField(event.data, 'release')
    if (typeof claimed === 'string' && parsePluginSelectionMessage(event.data, claimed)?.event === PluginSelectionEvent.Ready) {
      heldReady = event.data
    }
    return
  }
  if (message.event === PluginSelectionEvent.Ready) {
    frameReady.value = true
    tellFrame()
  } else if (selection.active.value && message.event === PluginSelectionEvent.Toggle) {
    void selection.toggle(props.block.selection.route, expectedRelease.value, message.id)
  } else if (selection.active.value && message.event === PluginSelectionEvent.Exit) {
    selection.active.value = false
  }
}

/**
 * Leaves the mode on Esc when the focus is in the panel; inside the frame the script reports it.
 *
 * @param event - The key.
 * @returns Nothing.
 */
const onKeydown = (event: KeyboardEvent): void => {
  if (selection && event.key === 'Escape' && selection.active.value) {
    selection.active.value = false
  }
}

/**
 * Turns the mode on or off.
 *
 * @returns Nothing.
 */
const toggleMode = (): void => {
  if (!selection) {
    return
  }
  selection.active.value = !selection.active.value
  if (selection.active.value) {
    selection.focus()
  }
}

/**
 * Asks for a new frame: the address is read again first, since the one on screen may have been good for one use only.
 *
 * @returns Nothing.
 */
const drawAgain = (): void => {
  if (interactive.value) {
    return
  }
  staleAddress ??= address.value
  redrawing = true
  void reload()
  redrawing = false
}

/**
 * Shows another group of sources: its source of the same label, so the reader stays on the live or the preview side, else
 * its first one.
 *
 * @param id - The group's id.
 * @returns Nothing.
 */
const chooseGroup = (id: string): void => {
  const sources = offered.value.filter(candidate => candidate.group?.id === id)
  const next = sources.find(candidate => candidate.label === source.value?.label) ?? sources[0]
  if (next) {
    chooseSource(next.id)
  }
}

/**
 * Shows the source the reader pressed.
 *
 * @param id - The source's id.
 * @returns Nothing.
 */
const chooseSource = (id: string): void => {
  chosen.value = true
  sourceId.value = id
}

/**
 * Whether the source on screen answered that it has no address yet, and the reader did not ask for it by name.
 *
 * @returns True when another source may show instead.
 */
const mayMoveOn = (): boolean =>
  !chosen.value && !loading.value && error.value === '' && (value.value === undefined || value.value === null || value.value === '')

/**
 * Shows the first other source that has an address, when the one on screen has none.
 *
 * @returns Resolves when a source was found or none has an address.
 */
const showFirstWithAddress = async (): Promise<void> => {
  const empty = sourceId.value
  if (searching.value || !mayMoveOn()) {
    return
  }
  searching.value = true
  for (const candidate of offered.value.filter(other => other.id !== empty && other.interactive !== true)) {
    const found = await readSource(readOf(candidate))
    // The reader pressed the switch, or a refresh began, while this was read: theirs counts, and the refresh asks again.
    if (sourceId.value !== empty || !mayMoveOn()) {
      break
    }
    if (pluginFrameAddress(found, context.frameOrigins, window.location.origin) !== null) {
      sourceId.value = candidate.id
      break
    }
  }
  searching.value = false
}

/**
 * Checks the document once an address is admitted: this one holds the frame, or the page is loaded in full once.
 *
 * @returns Nothing.
 */
const checkDocument = (): void => {
  // Asked afresh on every move: a frame this document could hold on one page says nothing about the next.
  documentReady.value = false
  insecureContext.value = false
  if (address.value === null) {
    return
  }
  const entry = performance.getEntriesByType('navigation')[0] as PerformanceNavigationTiming | undefined
  if (window.isSecureContext === false && !entry?.serverTiming?.length) {
    insecureContext.value = true
    return
  }
  const reloadKey = `${RELOAD_KEY_PREFIX}${route.path}`
  if (pluginDocumentLoaded(entry, route.path)) {
    sessionStorage.removeItem(reloadKey)
    documentReady.value = true
    return
  }
  if (sessionStorage.getItem(reloadKey) === null) {
    sessionStorage.setItem(reloadKey, '1')
    window.location.assign(window.location.href)
  }
}

watch([address, () => route.path], checkDocument)
onMounted(() => {
  if (selection) {
    window.addEventListener('message', onFrameMessage)
    window.addEventListener('keydown', onKeydown)
  }
})
onBeforeUnmount(() => {
  if (selection) {
    window.removeEventListener('message', onFrameMessage)
    window.removeEventListener('keydown', onKeydown)
    selections.close(selection)
  }
})
if (selection) {
  // What the frame draws follows what the panel holds, never the other way round.
  watch([selection.active, selection.chips], tellFrame, { deep: true })
}
// A new frame says again that it is ready, or says nothing and offers no selection.
watch(() => frameKey.value, () => {
  frameReady.value = false
  heldReady = null
})
// A selection names paths of one release; a new one may hold other content at them, so nothing carries over.
// `immediate`, so a release already known at mount reaches the chat's check too, not only a release that later changes.
watch(expectedRelease, (next, last) => {
  if (!selection) {
    return
  }
  selection.release.value = next
  if (last !== undefined && last !== '' && next !== last) {
    selection.clear()
    frameReady.value = false
    // The release on the preview moved: draw the new page, never the one the browser kept.
    drawAgain()
  }
  takeHeldReady()
}, { immediate: true })
watch(sourceId, () => {
  selection?.clear()
  frameReady.value = false
  heldReady = null
})
watch(sourceId, () => {
  // The address on screen is the last source's: the two may not share a frame, whose rights differ.
  staleAddress = undefined
  value.value = undefined
  void reload()
})
watch(offered, (sources) => {
  // The first source is left alone: it is where the block starts, and what it falls back to.
  if (sourceId.value !== props.block.sources[0]?.id && !sources.some(candidate => candidate.id === sourceId.value)) {
    sourceId.value = props.block.sources[0]?.id ?? ''
  }
})
watch(() => (props.block.id ? context.refreshes.value[props.block.id] ?? 0 : 0), () => {
  // A note says which content the frame holds, so with one only a changed note draws a new frame: a follow-up reads
  // this block every few seconds, and a site that reloads each time could not be looked at.
  if (!interactive.value && !props.block.note) {
    staleAddress ??= address.value
  }
})
watch(loading, (reading) => {
  if (!reading) {
    void showFirstWithAddress()
  }
  if (!reading && staleAddress !== undefined) {
    // An address that changed is a new frame already.
    if (address.value === staleAddress) {
      revision.value += 1
    }
    staleAddress = undefined
  }
})
watch([sourceId, noteText], ([id, note], [lastId, lastNote]) => {
  if (id === lastId && note !== lastNote && lastNote !== '') {
    drawAgain()
  }
})
</script>

<style scoped>
.plugin-preview-note {
  animation: plugin-preview-note-in 0.5s var(--ease-spring) 0.2s both;
}

@keyframes plugin-preview-note-in {
  from {
    opacity: 0;
    transform: translateY(12px) scale(0.96);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-preview-note {
    animation: none;
  }
}
</style>
