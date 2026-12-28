<template>
  <UiGrid cols="2" gap="sm" :data-testid="testid">
    <UiInput
      :model-value="modelValue.firstName"
      :label="$t('contactPerson.firstName')"
      :placeholder="$t('contactPerson.firstNamePlaceholder')"
      :error="errors.firstName"
      :disabled="disabled"
      :testid="`${testid}-firstName`"
      required
      @update:model-value="edit('firstName', String($event))"
    />
    <UiInput
      :model-value="modelValue.lastName"
      :label="$t('contactPerson.lastName')"
      :placeholder="$t('contactPerson.lastNamePlaceholder')"
      :error="errors.lastName"
      :disabled="disabled"
      :testid="`${testid}-lastName`"
      required
      @update:model-value="edit('lastName', String($event))"
    />
    <UiInput
      :model-value="modelValue.email"
      :type="UiInputType.Email"
      :label="$t('contactPerson.email')"
      :placeholder="$t('contactPerson.emailPlaceholder')"
      :error="errors.email"
      :disabled="disabled"
      :testid="`${testid}-email`"
      required
      @update:model-value="edit('email', String($event))"
    />
    <UiPhoneInput
      :model-value="modelValue.phone ?? ''"
      :label="$t('contactPerson.phone')"
      :error="errors.phone"
      :disabled="disabled"
      :testid="`${testid}-phone`"
      required
      @update:model-value="edit('phone', $event)"
    />
  </UiGrid>
</template>

<script setup lang="ts">
/**
 * ContactPersonFields: the four fields of one person (first name, last name, e-mail, phone), used
 * for a domain's role contacts and for the payer of an order. It owns no state: it shows the
 * person it is given and reports the whole person after each edit.
 */
import type { ContactPerson } from '~/types/contactperson'
import { UiInputType } from '~/utils/ui/enums'

/** Props of ContactPersonFields. */
interface Props {
  /** The person being edited (v-model). */
  modelValue: ContactPerson
  /** The API's refusal of each field, by field name. */
  errors?: Partial<Record<keyof ContactPerson, string>>
  /** Disables every field. */
  disabled?: boolean
  /** `data-testid` of the group and the prefix of each field's. */
  testid: string
}

/** The props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  errors: () => ({}),
  disabled: false,
})

/** Events the component raises. */
const emit = defineEmits<{
  /** The reader edited a field; carries the whole person. */
  'update:modelValue': [value: ContactPerson]
}>()

/**
 * Reports the person with one field changed.
 *
 * @param key - The field that changed.
 * @param value - Its new value.
 */
const edit = (key: keyof ContactPerson, value: string): void => {
  emit('update:modelValue', { ...props.modelValue, [key]: value })
}
</script>
