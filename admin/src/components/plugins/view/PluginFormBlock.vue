<script setup lang="ts">
/**
 * Fields sent as one JSON object to one of the plugin's admin routes, named by `{ method, path }`: text,
 * number, address, secret, several lines, a choice or a switch. A refusal's sentence is shown under the
 * form and its field sentences under their fields (the API's `detail` and `errors`); a success shows the
 * plugin's `message`, if any, reads the named blocks again, empties every field when the submit asks for
 * `resetOnSuccess`, and runs its `followUp`. Validation is the server's: the form sends what was typed.
 *
 * With a `repeatUntil` one submit sends the same values again until the reply says the work is over: the button
 * stays busy and the sentence of each answer is the progress. The blocks are read again only at the end, since a
 * form that hides once the work began would end it; after a refusal part way, sending again goes on from there.
 *
 * A submit with a `confirm` question asks it first and sends nothing until the reader agrees. The body is
 * fixed when the form is submitted, so what the reader confirmed is what is sent.
 */
import { computed, ref } from 'vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiCard from '@/components/ui/UiCard.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiField from '@/components/ui/UiField.vue'
import UiForm from '@/components/ui/UiForm.vue'
import UiHeading from '@/components/ui/UiHeading.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiNumberInput from '@/components/ui/UiNumberInput.vue'
import UiSecretField from '@/components/ui/UiSecretField.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiStatusMessage from '@/components/ui/UiStatusMessage.vue'
import UiText from '@/components/ui/UiText.vue'
import UiTextarea from '@/components/ui/UiTextarea.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { usePluginRepeatedCall } from '@/composables/usePluginRepeatedCall'
import { usePluginFollowUp, usePluginView } from '@/composables/usePluginView'
import { fieldInputType, PLUGIN_FIELD_RENDERINGS } from '@/lib/fieldControls'
import { readPluginField } from '@/lib/pluginView'
import { FieldControl } from '@/types/fieldcontrol'
import { PluginFieldType } from '@/types/pluginview'
import type { PluginCallResult, PluginFormBlock, PluginFormField } from '@/types/pluginview'
import { UiButtonType, UiButtonVariant } from '@/utils/ui/button'
import { UiCardPadding } from '@/utils/ui/card'
import { UiDialogVariant } from '@/utils/ui/dialog'
import { UiAlignItems, UiGap, UiJustify, UiDirection } from '@/utils/ui/layout'
import { UiHeadingVariant, UiLabelVariant, UiTextSize } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'
import { UiActionKind } from '@/utils/ui/actions'

/** Props for PluginFormBlock. */
const props = defineProps<{
  /** The block. */
  block: PluginFormBlock
}>()

/** One choice of a select field, as the kit draws it. */
interface FieldOption {
  /** The value sent. */
  value: string
  /** The text shown: the value itself, since the view gives choices no labels. */
  label: string
}

/** The view's context: values and refresh. */
const context = usePluginView()
/** Makes the call, again and again when the view asks for it. */
const call = usePluginRepeatedCall()
/** Starts the follow-up refresh; the view ends it when the page is left. */
const followUp = usePluginFollowUp(() => props.block.id)

/**
 * The empty text values: every text field empty.
 *
 * @returns The values, by field key.
 */
const emptyTexts = (): Record<string, string> =>
  Object.fromEntries(props.block.fields.filter((field) => field.type !== PluginFieldType.Boolean).map((field) => [field.key, '']))

/**
 * The empty switch values: every switch off.
 *
 * @returns The values, by field key.
 */
const emptyFlags = (): Record<string, boolean> =>
  Object.fromEntries(props.block.fields.filter((field) => field.type === PluginFieldType.Boolean).map((field) => [field.key, false]))

/** The text values, by field key. */
const texts = ref<Record<string, string>>(emptyTexts())
/** The switch values, by field key. */
const flags = ref<Record<string, boolean>>(emptyFlags())
/** True while the form is being sent. */
const sending = ref(false)
/** The sentence of the last send: the plugin's `message`, or the refusal; empty when there is none. */
const message = ref('')
/** Whether the last send failed. */
const failed = ref(false)
/** The refusal's sentence per field. */
const fieldErrors = ref<Record<string, string>>({})
/** Whether the confirmation is open. */
const confirming = ref(false)

/** The body fixed when the form was submitted; the call sends this one. */
let pending: Record<string, unknown> = {}

/** The tone of the sentence under the form. */
const messageTone = computed<UiTone>(() => (failed.value ? UiTone.Danger : UiTone.Success))

/**
 * The choices of a select field.
 *
 * @param field - The field.
 * @returns The options, each shown as the value it sends.
 */
const optionsOf = (field: PluginFormField): FieldOption[] => (field.options ?? []).map((option) => ({ value: option, label: option }))

/**
 * The value of a number field as the number the stepper shows.
 *
 * @param key - The field key.
 * @returns The number, or null while the field is empty or holds text that is not a number.
 */
const numberOf = (key: string): number | null => {
  const text = texts.value[key] ?? ''
  const parsed = Number(text)
  return text.trim() === '' || Number.isNaN(parsed) ? null : parsed
}

/**
 * Sets one number value, kept as text like every other field; the body sends it as a number.
 *
 * @param key - The field key.
 * @param value - The entered number; null (the field was cleared) stores the empty string.
 * @returns Nothing.
 */
const setNumber = (key: string, value: number | null): void => {
  setText(key, value === null ? '' : String(value))
}

/**
 * Sets one text value.
 *
 * @param key - The field key.
 * @param value - The new value.
 * @returns Nothing.
 */
const setText = (key: string, value: string): void => {
  texts.value = { ...texts.value, [key]: value }
}

/**
 * Sets one switch value.
 *
 * @param key - The field key.
 * @param value - The new value.
 * @returns Nothing.
 */
const setFlag = (key: string, value: boolean): void => {
  flags.value = { ...flags.value, [key]: value }
}

/**
 * The body sent: every field under its key, numbers as numbers and switches as booleans. A number that
 * does not parse is sent as typed, so the plugin's own refusal names it.
 *
 * @returns The body.
 */
const body = (): Record<string, unknown> => Object.fromEntries(props.block.fields.map((field) => {
  if (field.type === PluginFieldType.Boolean) {
    return [field.key, flags.value[field.key] ?? false]
  }
  const text = texts.value[field.key] ?? ''
  const number = Number(text)
  return [field.key, field.type === PluginFieldType.Number && text.trim() !== '' && Number.isFinite(number) ? number : text]
}))

/**
 * Fixes the body and sends it, after the confirmation when the submit asks for one.
 *
 * @returns Nothing.
 */
const start = (): void => {
  if (sending.value) {
    return
  }
  pending = body()
  if (props.block.submit.confirm) {
    confirming.value = true
    return
  }
  void submit()
}

/**
 * Shows how a send ended: the plugin's `message` or the refusal, with its field sentences.
 *
 * @param result - The answer.
 * @returns Nothing.
 */
const show = (result: PluginCallResult): void => {
  confirming.value = false
  failed.value = !result.ok
  fieldErrors.value = result.fieldErrors
  const answered = readPluginField(result.data, 'message')
  message.value = result.ok ? (typeof answered === 'string' ? answered : '') : result.error
}

/**
 * Sends the fixed body.
 *
 * @returns Resolves when the call has ended.
 */
const submit = async (): Promise<void> => {
  if (sending.value) {
    return
  }
  sending.value = true
  const { result, finished } = await call(props.block.submit.route, pending, props.block.submit.repeatUntil, show)
  sending.value = false
  show(result)
  if (result.ok) {
    // Work given up part way keeps what was typed, so sending it again goes on.
    if (finished && props.block.submit.resetOnSuccess === true) {
      texts.value = emptyTexts()
      flags.value = emptyFlags()
    }
    context.refresh(props.block.submit.refresh ?? [])
    if (finished) {
      followUp(props.block.submit.followUp)
    }
  }
}
</script>

<template>
  <UiCard :padding="UiCardPadding.Md" data-testid="plugin-form">
    <UiForm stacked @submit="start">
      <UiHeading v-if="block.title" :level="3" :variant="UiHeadingVariant.Card">{{ block.title }}</UiHeading>
      <template v-for="field in block.fields" :key="field.key">
        <UiLabel v-if="PLUGIN_FIELD_RENDERINGS[field.type].control === FieldControl.Toggle" :variant="UiLabelVariant.Inline">
          <UiToggle
            :model-value="flags[field.key] ?? false"
            :data-testid="`plugin-form-${field.key}`"
            @update:model-value="setFlag(field.key, $event)"
          />
          <UiText :size="UiTextSize.Sm">{{ field.label }}</UiText>
        </UiLabel>
        <UiField
          v-else
          :label="field.label"
          :required="field.required"
          :error="fieldErrors[field.key]"
          :error-testid="`plugin-form-${field.key}-error`"
        >
          <template #default="{ id, invalid }">
            <UiSelect
              v-if="PLUGIN_FIELD_RENDERINGS[field.type].control === FieldControl.Select"
              :id="id"
              :model-value="texts[field.key] ?? ''"
              :options="optionsOf(field)"
              :invalid="invalid"
              :placeholder="field.placeholder ?? field.label"
              :data-testid="`plugin-form-${field.key}`"
              @update:model-value="setText(field.key, $event)"
            />
            <UiTextarea
              v-else-if="PLUGIN_FIELD_RENDERINGS[field.type].control === FieldControl.Textarea"
              :id="id"
              :model-value="texts[field.key] ?? ''"
              :invalid="invalid"
              :required="field.required"
              :placeholder="field.placeholder ?? field.label"
              :data-testid="`plugin-form-${field.key}`"
              @update:model-value="setText(field.key, $event)"
            />
            <UiSecretField
              v-else-if="PLUGIN_FIELD_RENDERINGS[field.type].control === FieldControl.Secret"
              :id="id"
              :model-value="texts[field.key] ?? ''"
              :has-value="false"
              :invalid="invalid"
              :placeholder="field.placeholder ?? field.label"
              :testid="`plugin-form-${field.key}`"
              @update:model-value="setText(field.key, $event)"
            />
            <UiNumberInput
              v-else-if="PLUGIN_FIELD_RENDERINGS[field.type].control === FieldControl.Number"
              :id="id"
              :model-value="numberOf(field.key)"
              nullable
              :min="field.min ?? undefined"
              :max="field.max ?? undefined"
              :invalid="invalid"
              :required="field.required"
              :placeholder="field.placeholder ?? field.label"
              :data-testid="`plugin-form-${field.key}`"
              @update:model-value="setNumber(field.key, $event)"
            />
            <UiInput
              v-else
              :id="id"
              :model-value="texts[field.key] ?? ''"
              :type="fieldInputType(PLUGIN_FIELD_RENDERINGS[field.type])"
              :invalid="invalid"
              :required="field.required"
              :placeholder="field.placeholder ?? field.label"
              :data-testid="`plugin-form-${field.key}`"
              @update:model-value="setText(field.key, $event)"
            />
          </template>
        </UiField>
      </template>
      <UiStatusMessage :message="message || null" :tone="messageTone" data-testid="plugin-form-message" />
      <UiStack :direction="UiDirection.Row" :justify="UiJustify.End" :align="UiAlignItems.Center" :gap="UiGap.Sm">
        <UiButton :action="UiActionKind.Save" :variant="UiButtonVariant.Primary" :type="UiButtonType.Submit" :loading="sending" :disabled="sending" data-testid="plugin-form-submit">{{ block.submit.label }}</UiButton>
      </UiStack>
    </UiForm>
    <UiDialog
      v-if="block.submit.confirm"
      :open="confirming"
      :variant="UiDialogVariant.Confirm"
      :title="block.submit.confirm"
      :confirm-label="block.submit.label"
      :loading="sending"
      :tone="UiTone.Warning"
      @confirm="submit"
      @close="confirming = false"
    />
  </UiCard>
</template>
