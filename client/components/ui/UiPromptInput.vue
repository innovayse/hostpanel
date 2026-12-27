<template>
  <div :class="frameClasses">
    <div v-if="$slots.top" class="flex flex-wrap gap-1.5">
      <slot name="top" />
    </div>
    <textarea
      ref="field"
      :value="modelValue"
      :placeholder="placeholder"
      :aria-label="label"
      :disabled="disabled"
      :maxlength="maxLength"
      :data-testid="testid"
      rows="1"
      class="max-h-40 min-h-10 w-full resize-none overflow-y-auto bg-transparent px-1 py-2 text-base leading-6 text-rd-text outline-none placeholder:text-rd-faint"
      @input="handleInput"
      @keydown.enter.exact="handleEnter"
    />
    <div class="flex items-center justify-between gap-2">
      <div v-if="$slots.tools" class="shrink-0">
        <slot name="tools" />
      </div>
      <div class="min-w-0 flex-1">
        <slot name="hint" />
      </div>
      <span v-if="showCount" class="shrink-0 text-xs text-rd-faint" data-testid="ui-chat-input-count">{{ length }}/{{ maxLength }}</span>
      <div class="shrink-0">
        <slot name="action" />
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
/**
 * UiPromptInput: the composer of an assistant chat. A rounded box with an optional row above the text (`top`: what the
 * message will carry, such as picked elements), a field that grows from one line to about six as the reader types, and a
 * footer with the chat's own controls (`tools`) and a quiet hint (`hint`) on the left and the send control (`action`) on the right.
 *
 * The text is 16px at every width, below which a phone's browser zooms the page as the field takes the focus.
 *
 * Enter asks to send (`submit`) and Shift+Enter makes a new line; an Enter that confirms an input-method composition is
 * left alone. The character count shows only near the limit. The whole box shows the accent border and a soft focus ring
 * while the field has focus.
 */
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'

/** The share of `maxLength` from which the character count shows. */
const COUNT_SHOWN_FROM = 0.8

/** Props of UiPromptInput. */
interface Props {
  /** The text (v-model). */
  modelValue: string
  /** Hint shown inside the empty field. */
  placeholder: string
  /** Accessible name of the field, since it has no visible label. */
  label: string
  /** The most characters the field takes; the count shows near it. */
  maxLength?: number
  /** Disables the field. */
  disabled?: boolean
  /** `data-testid` of the field. */
  testid?: string
}

/** Props with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  maxLength: undefined,
  disabled: false,
  testid: undefined,
})

/** The events of UiPromptInput. */
const emit = defineEmits<{
  /** The reader changed the text. */
  'update:modelValue': [value: string]
  /** The reader pressed Enter without Shift. */
  submit: []
}>()

/** The field. */
const field = ref<HTMLTextAreaElement | null>(null)

/** The number of characters typed. */
const length = computed(() => props.modelValue.length)

/** Whether the count shows: only once the text is near the limit. */
const showCount = computed(() => props.maxLength !== undefined && length.value >= props.maxLength * COUNT_SHOWN_FROM)

/** Class list of the box. */
const frameClasses = computed(() => [
  'flex w-full flex-col gap-1 rounded-xl border border-rd-line bg-rd-surface-2 px-2.5 pb-2 pt-1.5 max-md:rounded-[1.75rem] max-md:px-3 hover:border-rd-line-strong',
  'transition duration-base ease-[var(--rd-ease)] focus-within:border-rd-accent-edge focus-within:ring-4 focus-within:ring-rd-accent/15',
  props.disabled ? 'cursor-not-allowed opacity-60' : '',
].filter(Boolean).join(' '))

/**
 * Fits the field to its text; `max-h-40` stops it, after which it scrolls. A field that is not shown measures 0 and keeps
 * its automatic height; the size observer fits it once it is shown.
 *
 * @returns Nothing.
 */
const fit = (): void => {
  const element = field.value
  if (element) {
    element.style.height = 'auto'
    if (element.scrollHeight > 0) {
      element.style.height = `${element.scrollHeight}px`
    }
  }
}

/**
 * Forwards the typed text.
 *
 * @param event - The native input event.
 * @returns Nothing.
 */
const handleInput = (event: Event): void => {
  emit('update:modelValue', (event.target as HTMLTextAreaElement).value)
}

/**
 * Turns Enter into a send, unless it confirms an input-method composition.
 *
 * @param event - The native key event.
 * @returns Nothing.
 */
const handleEnter = (event: KeyboardEvent): void => {
  if (event.isComposing) {
    return
  }
  event.preventDefault()
  emit('submit')
}

/**
 * Puts the keyboard focus in the field.
 *
 * @returns Nothing.
 */
const focus = (): void => {
  field.value?.focus()
}

/** The frame a fit waits for; cancelled when the field goes away. */
let frame = 0

/**
 * Fits the field in the next frame, so the observer's own callback never changes the layout it reports.
 *
 * @returns Nothing.
 */
const fitNextFrame = (): void => {
  cancelAnimationFrame(frame)
  frame = requestAnimationFrame(fit)
}

/** Fits the field again whenever it changes size, which is also when it becomes visible. */
let observer: ResizeObserver | null = null

onMounted(() => {
  fit()
  if (field.value) {
    observer = new ResizeObserver(fitNextFrame)
    observer.observe(field.value)
  }
})
onBeforeUnmount(() => {
  cancelAnimationFrame(frame)
  observer?.disconnect()
  observer = null
})
watch(() => props.modelValue, () => nextTick(fit))

/** The handle the parent reaches the field through. */
defineExpose({ focus })
</script>
