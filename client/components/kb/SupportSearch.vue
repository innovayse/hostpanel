<template>
  <UiForm spacing="none" class="w-full" :data-testid="`${testid}-form`" @submit="onSubmit">
    <UiStack direction="row" align="center" gap="xs" :class="FRAME_CLASSES" @keydown.esc="clear">
      <UiInput
        :model-value="modelValue"
        class="min-w-0 flex-1"
        :placeholder="placeholder"
        :size="UiSize.Lg"
        autocomplete="off"
        :testid="`${testid}-input`"
        @update:model-value="emit('update:modelValue', $event)"
      >
        <template #prefix>
          <Search :size="20" :stroke-width="2" class="text-rd-muted transition-colors duration-300 group-focus-within:text-rd-accent" />
        </template>
      </UiInput>

      <UiButton
        v-if="modelValue"
        variant="ghost"
        size="sm"
        pill
        class="shrink-0 rd-pop"
        :hint="t('rdSupport.search.clear')"
        :data-testid="`${testid}-clear`"
        @click="clear"
      >
        <X :size="16" :stroke-width="2" />
      </UiButton>

      <UiButton
        v-if="submitLabel"
        variant="bare"
        type="submit"
        size="lg"
        class="rd-btn-brand shrink-0 rounded-[var(--rd-r)] px-5 font-semibold"
        :data-testid="`${testid}-submit`"
      >
        <Search :size="16" :stroke-width="2.2" class="sm:mr-2" />
        <UiBlock as="span" class="hidden sm:inline">{{ submitLabel }}</UiBlock>
      </UiButton>
    </UiStack>
  </UiForm>
</template>

<script setup lang="ts">
/**
 * KbSupportSearch: the large search field of the support hero.
 *
 * A raised field that glows in the brand colour while it has focus, with a clear button once something is typed and,
 * when `submitLabel` is set, a gradient submit button (a page that filters in place leaves it out: every keystroke
 * already narrows the list). Escape clears it. Emits the text as `v-model`, `submit` with the trimmed text and `clear`.
 */
import { Search, X } from 'lucide-vue-next'
import { UiSize } from '~/utils/ui/enums'

/** Props of KbSupportSearch. */
interface Props {
  /** The text typed (v-model). */
  modelValue: string
  /** Grey hint inside the empty field. */
  placeholder: string
  /** Label of the submit button; no button when omitted. */
  submitLabel?: string
  /** Base `data-testid`: the form, field, clear and submit get `-form`, `-input`, `-clear` and `-submit`. */
  testid?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  submitLabel: undefined,
  testid: 'support-search',
})

/** Events of KbSupportSearch. */
const emit = defineEmits<{
  /** The text changed. */
  'update:modelValue': [value: string]
  /** The search was submitted, with the trimmed text. */
  submit: [value: string]
  /** The field was cleared. */
  clear: []
}>()

/** Translates a key in the active language. */
const { t } = useI18n()

/**
 * The raised frame around the field: it lifts and glows on focus, and the inner field drops its own frame so the
 * frame reads as the field.
 */
const FRAME_CLASSES = [
  'group relative w-full rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface p-1.5 shadow-[var(--rd-shadow-1)]',
  'transition duration-300 hover:border-rd-line-strong',
  'focus-within:-translate-y-0.5 focus-within:border-rd-accent/60 focus-within:shadow-glow-primary focus-within:ring-4 focus-within:ring-rd-accent/15',
  '[&_input]:border-transparent [&_input]:bg-transparent [&_input]:shadow-none',
  '[&_input:focus-visible]:ring-0 [&_input:focus-visible]:ring-offset-0 [&_input:focus-visible]:border-transparent',
].join(' ')

/** Sends the trimmed text as a submit. */
const onSubmit = (): void => {
  emit('submit', props.modelValue.trim())
}

/** Empties the field and tells the page. */
const clear = (): void => {
  emit('update:modelValue', '')
  emit('clear')
}
</script>
