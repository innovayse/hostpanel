<template>
  <UiStack gap="md" :data-testid="testid">
    <UiStack gap="xs">
      <UiHeading :level="3" size="subsection">{{ $t('checkout.payer.title') }}</UiHeading>
      <UiText size="sm" tone="muted">{{ $t('checkout.payer.hint') }}</UiText>
    </UiStack>

    <UiStack direction="row" wrap gap="lg">
      <UiRadio
        v-for="option in options"
        :key="option.value"
        :name="groupName"
        :value="option.value"
        :label="option.label"
        :model-value="selection.choice"
        :disabled="disabled || !!lockedLink"
        :testid="`${testid}-${option.value}`"
        @update:model-value="choose(option.value)"
      />
    </UiStack>

    <UiAlert v-if="lockedLink" variant="info" :data-testid="`${testid}-locked`">
      {{ $t('checkout.payer.locked') }}
      <UiLink :to="lockedLink" :testid="`${testid}-locked-link`">{{ $t('checkout.payer.lockedLink') }}</UiLink>
    </UiAlert>

    <template v-else-if="showsFields">
      <UiText v-if="showsIncomplete" size="sm" tone="muted" :data-testid="`${testid}-incomplete`">
        {{ $t('checkout.payer.incomplete') }}
      </UiText>
      <!-- Keyed by the choice: the phone field must not carry what it showed for one person over to the other. -->
      <ClientContactPersonFields
        :key="selection.choice"
        :model-value="person"
        :errors="errors"
        :disabled="disabled"
        :testid="`${testid}-fields`"
        @update:model-value="edit"
      />
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * PayerBlock: who pays an order, shared by both checkout templates, the domain renewal and the
 * domain transfer. The account owner pays unless another person is chosen. The four fields show
 * for another person, for a signed-in owner whose account lacks one of them, and for any refusal
 * of a payer field. It owns no state: the choice is the parent's.
 */
import { computed, useId } from 'vue'
import ClientContactPersonFields from '~/components/client/ContactPersonFields.vue'
import type { ContactPerson } from '~/types/contactperson'
import { PayerChoice } from '~/types/payerchoice'
import type { PayerSelection } from '~/types/payerselection'
import { isPersonComplete, payerOf } from '~/utils/payer'

/** Props of PayerBlock. */
interface Props {
  /** The choice and what was typed (v-model:selection). */
  selection: PayerSelection
  /** The account owner's details, which both choices start from. */
  account: ContactPerson
  /** Whether the account's missing details are to be completed here; false for a guest, whose own form asks them. */
  completable?: boolean
  /** The API's refusal of each payer field, by field name. */
  errors?: Partial<Record<keyof ContactPerson, string>>
  /** Disables the choice and the fields. */
  disabled?: boolean
  /** The invoice page of an order already placed whose payer can only be changed there; null while it can be changed here. */
  lockedLink?: string | null
  /** `data-testid` of the block and the prefix of those inside it. */
  testid?: string
}

/** The props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  completable: false,
  errors: () => ({}),
  disabled: false,
  lockedLink: null,
  testid: 'payer',
})

/** Events of PayerBlock. */
const emit = defineEmits<{
  /** The reader chose who pays or edited a field; carries the whole selection. */
  'update:selection': [value: PayerSelection]
}>()

/** Translates a key into the active locale. */
const { t } = useI18n()

/** The radio group's name, unique per block on a page. */
const groupName = useId()

/** The two choices. */
const options = computed(() => [
  { value: PayerChoice.Self, label: t('checkout.payer.self') },
  { value: PayerChoice.Other, label: t('checkout.payer.other') },
])

/** The person the fields show. */
const person = computed(() => payerOf(props.selection, props.account))

/** Whether the owner pays and their account lacks a detail. */
const showsIncomplete = computed(() =>
  props.selection.choice === PayerChoice.Self && props.completable && !isPersonComplete(props.account))

/** Whether the four fields are on screen. */
const showsFields = computed(() =>
  props.selection.choice === PayerChoice.Other
  || showsIncomplete.value
  || props.selection.own !== null
  || Object.keys(props.errors).length > 0)

/**
 * Reports who pays.
 *
 * @param choice - The chosen option.
 */
const choose = (choice: PayerChoice): void => {
  emit('update:selection', { ...props.selection, choice })
}

/**
 * Reports an edit of the person on screen, kept under the current choice.
 *
 * @param value - The whole person after the edit.
 */
const edit = (value: ContactPerson): void => {
  if (props.selection.choice === PayerChoice.Other) {
    emit('update:selection', { ...props.selection, other: value })
    return
  }
  const changed = Object.entries(value).filter(([key, field]) => field !== person.value[key as keyof ContactPerson])
  emit('update:selection', { ...props.selection, own: { ...props.selection.own, ...Object.fromEntries(changed) } })
}
</script>
