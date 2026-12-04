<script setup lang="ts">
/**
 * The days before the end of a free trial on which a reminder is emailed: one removable chip per day, a number field to
 * add another, and a line saying on which days of the trial the emails go out.
 *
 * A number left in the field is added when the field is left, so saving the form never drops it unnoticed. A day the API
 * would refuse (below 1, not before the end of the trial, repeated) is not added, and the reason is shown.
 */
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import UiButton from '@/components/ui/UiButton.vue'
import UiNumberInput from '@/components/ui/UiNumberInput.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import UiValueChips from '@/components/ui/UiValueChips.vue'
import { UiActionKind } from '@/utils/ui/actions'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'
import type { UiValueChip } from '@/utils/ui/valueChip'

const { t, locale } = useI18n()

/** Props for TrialReminderDays. */
const props = defineProps<{
  /** The reminder days, in days before the end of the trial. */
  modelValue: number[]
  /** Length of the trial in days; null while the field is empty. */
  trialDays: number | null
  /** Most reminders the API accepts; null while its limits are not loaded. */
  max: number | null
  /** Id of the number field, so the caption can point at it. */
  id?: string
  /** Id of the element that describes the value. */
  describedby?: string
}>()

const emit = defineEmits<{
  /** Emitted with the new days, the earliest reminder first. */
  'update:modelValue': [value: number[]]
  /** Emitted with whether a typed number is waiting that is not a reminder yet; the form must not drop it. */
  'update:pending': [value: boolean]
}>()

/** The number being typed. */
const draft = ref<number | null>(null)

/** Why the typed number was not added, null when there is nothing to say. */
const refusal = ref<string | null>(null)

/** Whether no further reminder fits. */
const full = computed<boolean>(() => props.max !== null && props.modelValue.length >= props.max)

/** The days of the trial on which an email goes out; a reminder that does not fit the trial has none. */
const sendDays = computed<number[]>(() => {
  const days = props.trialDays
  if (days === null) {
    return []
  }
  return props.modelValue.filter((before) => before < days).map((before) => days - before).sort((a, b) => a - b)
})

/** The line under the chips: when the emails go out, or that there are none. */
const summary = computed<string | null>(() => {
  if (props.modelValue.length === 0) {
    return t('settings.productForm.trialReminderNone')
  }
  if (sendDays.value.length === 0) {
    return null
  }
  return t('settings.productForm.trialReminderSummary', {
    days: props.trialDays,
    list: new Intl.ListFormat(locale.value).format(sendDays.value.map(String)),
  })
})

/** The reminders that no longer fit a shortened trial. */
const outside = computed<number[]>(() =>
  props.trialDays === null ? [] : props.modelValue.filter((before) => before >= (props.trialDays ?? 0)))

/** One chip per reminder. */
const chips = computed<UiValueChip[]>(() => props.modelValue.map((day) => ({
  key: day,
  label: t('settings.productForm.trialReminderChip', { count: day }, day),
  removeLabel: t('settings.productForm.trialReminderRemove', { count: day }, day),
  testid: `trial-reminder-${day}`,
  removeTestid: `trial-reminder-remove-${day}`,
  invalid: outside.value.includes(day),
})))

/** Adds the typed number, or says why it cannot be a reminder. */
const add = (): void => {
  const value = draft.value
  if (value === null || full.value) {
    return
  }
  if (!Number.isInteger(value) || value < 1) {
    refusal.value = t('settings.productForm.trialReminderNotWhole')
    return
  }
  if (props.trialDays !== null && value >= props.trialDays) {
    refusal.value = t('settings.productForm.trialReminderTooLate', { days: props.trialDays })
    return
  }
  if (props.modelValue.includes(value)) {
    refusal.value = t('settings.productForm.trialReminderRepeated')
    return
  }
  emit('update:modelValue', [...props.modelValue, value].sort((a, b) => b - a))
  draft.value = null
}

/**
 * Removes one reminder.
 *
 * @param day - The reminder to remove.
 */
const remove = (day: number): void => {
  emit('update:modelValue', props.modelValue.filter((value) => value !== day))
}

watch(draft, () => {
  refusal.value = null
})

watch(() => draft.value !== null, (pending) => {
  emit('update:pending', pending)
}, { immediate: true })
</script>

<template>
  <UiStack :gap="UiGap.Sm">
    <UiValueChips :chips="chips" @remove="remove" />

    <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :gap="UiGap.Sm" wrap>
      <UiNumberInput
        :id="id"
        v-model="draft"
        nullable
        :min="1"
        :step="1"
        :suffix="t('settings.productForm.trialReminderSuffix')"
        :placeholder="t('settings.productForm.trialReminderDaysPlaceholder')"
        :disabled="full"
        :invalid="refusal !== null"
        :describedby="describedby"
        class="w-52"
        data-testid="trial-reminder-input"
        @keydown.enter.prevent="add"
        @focusout="add"
      />
      <UiButton :action="UiActionKind.AddRow" :variant="UiButtonVariant.Secondary" :disabled="full || draft === null" data-testid="trial-reminder-add" @click="add">
        {{ t('settings.productForm.trialReminderAdd') }}
      </UiButton>
    </UiStack>

    <UiText v-if="refusal" :tone="UiTextTone.Danger" :size="UiTextSize.Sm" role="alert" data-testid="trial-reminder-refusal">{{ refusal }}</UiText>
    <UiText v-else-if="outside.length > 0" :tone="UiTextTone.Danger" :size="UiTextSize.Sm" role="alert" data-testid="trial-reminder-outside">
      {{ t('settings.productForm.trialReminderTooLate', { days: trialDays }) }}
    </UiText>
    <UiText v-if="summary" :tone="UiTextTone.Muted" :size="UiTextSize.Sm" data-testid="trial-reminder-summary">{{ summary }}</UiText>
  </UiStack>
</template>
