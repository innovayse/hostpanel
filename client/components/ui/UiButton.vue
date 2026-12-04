<template>
  <component
    :is="tag"
    v-bind="tagAttrs"
    :aria-busy="loading || undefined"
    :aria-label="hint"
    :title="hint"
    :class="buttonClasses"
  >
    <Loader2 v-if="loading" :size="16" :stroke-width="2" class="animate-spin mr-2" />
    <Icon v-else-if="icon" :name="icon" class="mr-2" />
    <slot />
  </component>
</template>

<script setup lang="ts">
/**
 * UiButton: the one button of the portal.
 *
 * Renders a `<button>`, an `<a>` (when `href` is set) or a `NuxtLink` (when `to` is set) with the
 * variant, size and focus look of the theme. `@click` and every other listener fall through to
 * the root element, so there is no emit to declare. While `loading` the button is disabled, marked
 * `aria-busy` and shows a spinner in place of the icon; its label stays. `hint` is the full phrase of an
 * action whose visible label is shortened because the icon already says the word (`PDF` for "Download PDF"):
 * it becomes the accessible name (`aria-label`) and the native tooltip (`title`) and must contain the
 * visible text (WCAG label in name).
 */
import { computed, resolveComponent } from 'vue'
import { Loader2 } from 'lucide-vue-next'
import { UiButtonType, UiButtonVariant, UiSize } from '~/utils/ui/enums'
import { BUTTON_SIZE_CLASSES, FOCUS_RING, FOCUS_RING_OFFSET } from '~/utils/ui/tones'

/** Props of UiButton. */
interface Props {
  /** Visual weight of the button. */
  variant?: `${UiButtonVariant}`
  /** Size step; medium when omitted. A bare button takes a step only when one is given. */
  size?: `${UiSize}`
  /** Native button type; ignored when rendered as a link. */
  type?: `${UiButtonType}`
  /** Disables the button. */
  disabled?: boolean
  /** Shows a spinner and disables the button. */
  loading?: boolean
  /** Name of a leading icon (Nuxt Icon). */
  icon?: string
  /** Stretches the button to the width of its container. */
  fullWidth?: boolean
  /** Fully rounded instead of a large radius. */
  pill?: boolean
  /** Internal route; renders a NuxtLink. */
  to?: string
  /** External URL; renders an anchor. */
  href?: string
  /** Anchor target, used with `href`. */
  target?: string
  /** Anchor rel, used with `href`. */
  rel?: string
  /** Full phrase for a shortened visible label; sets `aria-label` and `title`, and must contain the visible text. */
  hint?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  variant: UiButtonVariant.Primary,
  size: undefined,
  type: UiButtonType.Button,
  disabled: false,
  loading: false,
  fullWidth: false,
  pill: false,
  icon: undefined,
  to: undefined,
  href: undefined,
  target: undefined,
  rel: undefined,
  hint: undefined,
})

/** Frame and colours per variant, light and dark. */
const VARIANT_CLASSES: Record<UiButtonVariant, string> = {
  [UiButtonVariant.Primary]: 'bg-primary-700 text-on-primary hover:bg-primary-800 active:bg-primary-900',
  [UiButtonVariant.Secondary]: 'bg-surface-track text-text-primary hover:bg-border-strong active:bg-border-control',
  [UiButtonVariant.Outline]: 'border-2 border-text-accent text-text-accent hover:bg-primary-500/10 active:bg-primary-500/20',
  [UiButtonVariant.Ghost]: 'text-text-secondary hover:bg-surface-hover active:bg-surface-active',
  [UiButtonVariant.Subtle]: 'bg-primary-500/10 border border-primary-500/30 text-text-accent hover:bg-primary-500/15 hover:border-primary-500/50 active:bg-primary-500/25',
  [UiButtonVariant.Danger]: 'bg-status-red-fill text-on-brand hover:bg-status-red-fill-hover active:bg-status-red-fill-pressed',
  [UiButtonVariant.Bare]: '',
}

/** Colour of the focus-ring offset gap: the surface the button sits on, so the ring reads on white and on dark. */
const OFFSET_SURFACE = 'ring-offset-ui-surface'

/** Element or component to render. */
const tag = computed(() => {
  if (props.to) {
    return resolveComponent('NuxtLink')
  }
  if (props.href) {
    return 'a'
  }
  return 'button'
})

/** Attributes that belong to the chosen element. */
const tagAttrs = computed(() => {
  if (props.to) {
    return { to: props.to }
  }
  if (props.href) {
    return { href: props.href, target: props.target, rel: props.rel }
  }
  return { type: props.type, disabled: props.disabled || props.loading }
})

/** Class list of the root element. */
const buttonClasses = computed(() => {
  // `transition`, not `transition-all`: `focus:outline-none` sets a transparent outline, and
  // animating every property fades that outline in from the text colour, so a mouse press
  // flashes a visible outline the focus rules say only the keyboard may draw.
  // `ui-btn` and `ui-btn-<variant>` are template hooks: classic.css restyles them under .tpl-classic.
  // A label never grows wider than its container: on a phone a long one (a translated call to action)
  // wraps, centred, instead of pushing the page sideways; from `sm` up a label keeps to one line.
  const base = 'ui-btn inline-flex max-w-full items-center justify-center whitespace-normal break-words text-center sm:whitespace-nowrap font-medium transition duration-200 disabled:opacity-50 disabled:cursor-not-allowed'
  const width = props.fullWidth ? 'w-full' : ''
  const radius = props.pill ? 'rounded-full' : 'rounded-lg'
  // A bare button carries no palette: the screen owns it, and the offset ring (drawn in the page
  // colour) would show as a halo on a surface it does not know. It takes the kit size step only
  // when asked, so a bare button beside a field of the same step is exactly as tall as the field.
  if (props.variant === UiButtonVariant.Bare) {
    return [base, radius, FOCUS_RING, props.size ? BUTTON_SIZE_CLASSES[props.size as UiSize] : '', width].filter(Boolean).join(' ')
  }
  return [base, radius, `ui-btn-${props.variant}`, FOCUS_RING_OFFSET, OFFSET_SURFACE, VARIANT_CLASSES[props.variant as UiButtonVariant], BUTTON_SIZE_CLASSES[(props.size ?? UiSize.Md) as UiSize], width]
    .filter(Boolean)
    .join(' ')
})
</script>
