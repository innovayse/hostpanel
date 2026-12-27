<template>
  <UiCard tone="bare" padding="none" :class="['plugin-form rd-card overflow-hidden p-4', inPane ? '' : 'sm:p-8']" data-testid="plugin-form">
    <UiHeading v-if="block.title" :level="3" size="bare" :class="['font-display font-semibold tracking-tight text-rd-text', inPane ? 'mb-3 text-base' : 'mb-6 text-lg']" data-testid="plugin-form-heading">{{ block.title }}</UiHeading>
    <UiForm :error="failed ? message : undefined" :success="failed ? undefined : message || undefined" @submit="start">
      <UiBlock :class="['plugin-form-fields grid grid-cols-1 gap-x-6 gap-y-5', paired ? 'sm:grid-cols-2' : '']">
        <template v-for="field in block.fields" :key="field.key">
          <UiToggle
            v-if="field.type === PluginFieldType.Boolean"
            :class="paired ? 'sm:col-span-2' : ''"
            :model-value="flags[field.key] ?? false"
            :label="field.label"
            :testid="`plugin-form-${field.key}`"
            @update:model-value="flags[field.key] = $event"
          />
          <UiSelect
            v-else-if="field.type === PluginFieldType.Select"
            v-model="texts[field.key]"
            :label="field.label"
            :options="optionsOf(field)"
            :required="field.required"
            :placeholder="placeholderOf(field)"
            :error="fieldErrors[field.key]"
            :testid="`plugin-form-${field.key}`"
          />
          <UiTextarea
            v-else-if="field.type === PluginFieldType.Textarea"
            v-model="texts[field.key]"
            :class="paired ? 'sm:col-span-2' : ''"
            :label="field.label"
            :required="field.required"
            :placeholder="placeholderOf(field)"
            :error="fieldErrors[field.key]"
            :testid="`plugin-form-${field.key}`"
          />
          <UiInput
            v-else
            v-model="texts[field.key]"
            :type="inputType(field.type)"
            :label="field.label"
            :required="field.required"
            :placeholder="placeholderOf(field)"
            :min="field.min ?? undefined"
            :max="field.max ?? undefined"
            :error="fieldErrors[field.key]"
            :autocomplete="field.type === PluginFieldType.Secret ? 'off' : undefined"
            :testid="`plugin-form-${field.key}`"
          />
        </template>
      </UiBlock>
      <template #actions>
        <UiButton type="submit" :variant="UiButtonVariant.Primary" :loading="sending" :disabled="sending" class="w-full transition duration-base ease-out hover:-translate-y-0.5 hover:shadow-[var(--rd-shadow-2)] motion-reduce:hover:translate-y-0 sm:w-auto" data-testid="plugin-form-submit">{{ block.submit.label }}</UiButton>
      </template>
    </UiForm>
    <UiConfirmDialog
      v-if="block.submit.confirm"
      :open="confirming"
      :title="block.submit.confirm"
      :variant="UiConfirmVariant.Warning"
      :loading="sending"
      @confirm="submit"
      @cancel="confirming = false"
    />
  </UiCard>
</template>

<script setup lang="ts">
/**
 * PluginFormBlock. Fields sent as one JSON object to one of the plugin's routes, named by `{ method, path }`:
 * text, number, address, secret, several lines, a choice or a switch. A refusal's sentence is shown by the form and
 * its field sentences under their fields (both from the store, so from the API's `detail` and `errors`); a success
 * shows the plugin's `message`, if any, reads the named blocks again, empties every field when the submit asks for
 * `resetOnSuccess`, and runs its `followUp` (`usePluginFollowUp`). Validation is the server's: the form sends what was
 * typed and renders the answer.
 *
 * With a `repeatUntil` one submit sends the same values again until the reply says the work is over
 * (`usePluginRepeatedCall`): the button stays busy and the sentence of each answer is shown as the progress. The blocks are
 * read again and the fields emptied only at the end, since a form that hides once the work began would end it. A refusal
 * part way leaves the form as it is, and sending it again goes on from there.
 *
 * A submit with a `confirm` question asks it first and sends nothing until the reader agrees. The body is fixed when the
 * form is submitted, so what the reader confirmed is what is sent.
 *
 * The card is the redesigned surface (`rd-card`) with a real heading. Two or more one-line fields sit side by side from
 * the small breakpoint (a several-line field or a switch takes the whole row); a field without a
 * placeholder of the plugin's gets the panel's hint for its type, never its label twice. The submit button fills the row on a phone and sits right on a wider screen.
 * The card rises into place with a thin brand line along its top edge, its fields follow one after another, and the
 * submit button lifts under the pointer. Motion is off for readers who ask for less.
 */
import { usePluginRepeatedCall } from '~/composables/usePluginRepeatedCall'
import { usePluginFollowUp, usePluginPane, usePluginView } from '~/composables/usePluginView'
import type { PluginFormBlock, PluginFormField } from '~/types/pluginblock'
import type { PluginCallResult } from '~/types/plugincallresult'
import { PluginFieldType } from '~/types/pluginfieldtype'
import { UiButtonVariant, UiConfirmVariant, UiInputType } from '~/utils/ui/enums'
import { readPluginField } from '~/utils/plugins'

/** Props of PluginFormBlock. */
interface Props {
  /** The block. */
  block: PluginFormBlock
}

/** One choice of a select field, as the kit draws it. */
interface FieldOption {
  /** The value sent. */
  value: string
  /** The text shown: the value itself, since the view gives choices no labels. */
  label: string
}

/** The props. */
const props = defineProps<Props>()

/** Whether the form sits in a split pane, too narrow for the wide form spacing. */
const inPane = usePluginPane()

/** Translates the hints of fields the plugin gave none. */
const { t } = useI18n()
/** The view's context: values and refresh. */
const context = usePluginView()
/** Makes the call, again and again when the view asks for it. */
const call = usePluginRepeatedCall()
/** Starts the follow-up refresh; the view ends it when the page is left, not when this block hides. */
const followUp = usePluginFollowUp(() => props.block.id)

/**
 * The empty text values: every text field empty.
 *
 * @returns The values, by field key.
 */
const emptyTexts = (): Record<string, string> => Object.fromEntries(props.block.fields
  .filter(field => field.type !== PluginFieldType.Boolean)
  .map(field => [field.key, '']))

/**
 * The empty switch values: every switch off.
 *
 * @returns The values, by field key.
 */
const emptyFlags = (): Record<string, boolean> => Object.fromEntries(props.block.fields
  .filter(field => field.type === PluginFieldType.Boolean)
  .map(field => [field.key, false]))

/** Whether the fields sit two to a row: the form has at least two one-line fields (text, number, address, secret, choice). */
const paired = computed(() => props.block.fields
  .filter(field => field.type !== PluginFieldType.Boolean && field.type !== PluginFieldType.Textarea).length >= 2)

/** The text values, by field key; every text field starts empty. */
const texts = ref<Record<string, string>>(emptyTexts())
/** The switch values, by field key; every switch starts off. */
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

/**
 * The input type of a one-line field.
 *
 * @param type - The field type.
 * @returns The kit's input type; a secret is a password field, so it is not shown back.
 */
const inputType = (type: PluginFieldType): UiInputType => {
  switch (type) {
    case PluginFieldType.Number: return UiInputType.Number
    case PluginFieldType.Url: return UiInputType.Url
    case PluginFieldType.Secret: return UiInputType.Password
    default: return UiInputType.Text
  }
}

/**
 * The hint shown in an empty field: the plugin's own, or the panel's for that type of field.
 *
 * @param field - The field.
 * @returns The hint.
 */
const placeholderOf = (field: PluginFormField): string => field.placeholder || t(`plugins.fieldHint.${field.type}`)

/**
 * The choices of a select field.
 *
 * @param field - The field.
 * @returns The options, each shown as the value it sends.
 */
const optionsOf = (field: PluginFormField): FieldOption[] => (field.options ?? []).map(option => ({ value: option, label: option }))

/**
 * The body sent: every field under its key, numbers as numbers and switches as booleans. A number field that does
 * not parse is sent as typed, so the plugin's own refusal names it.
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

<style scoped>
.plugin-form {
  animation: plugin-form-in 0.5s var(--ease-out) both;
}

.plugin-form::before {
  content: "";
  position: absolute;
  inset: 0 0 auto;
  z-index: 1;
  height: 2px;
  background: var(--rd-grad);
  opacity: 0.85;
}

.plugin-form-fields > * {
  animation: plugin-form-in 0.4s var(--ease-out) both;
}

.plugin-form-fields > :nth-child(2) {
  animation-delay: 0.05s;
}

.plugin-form-fields > :nth-child(3) {
  animation-delay: 0.1s;
}

.plugin-form-fields > :nth-child(4) {
  animation-delay: 0.15s;
}

.plugin-form-fields > :nth-child(n + 5) {
  animation-delay: 0.2s;
}

@keyframes plugin-form-in {
  from {
    opacity: 0;
    transform: translateY(8px);
  }

  to {
    opacity: 1;
    transform: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .plugin-form,
  .plugin-form-fields > * {
    animation: none;
  }
}
</style>
