<template>
  <UiStack gap="sm" :data-testid="testid">
    <UiHeading :level="3">{{ $t(`client.domains.roleContacts.${role}`) }}</UiHeading>
    <UiText size="sm" tone="muted">{{ $t(`client.domains.roleContacts.${role}Hint`) }}</UiText>
    <slot />
    <ClientContactPersonFields
      :model-value="modelValue"
      :errors="errors"
      :disabled="disabled"
      :testid="fieldTestid"
      @update:model-value="edit"
    />
    <UiCheckbox
      :model-value="modelValue.shareWithRegistry"
      :label="$t('client.domains.roleContacts.share')"
      :description="$t('client.domains.roleContacts.shareHint')"
      :disabled="disabled"
      :testid="`${fieldTestid}-share`"
      @update:model-value="edit({ shareWithRegistry: $event })"
    />
    <UiCheckbox
      :model-value="modelValue.publishInWhois"
      :label="$t('client.domains.roleContacts.publish')"
      :description="$t('client.domains.roleContacts.publishHint')"
      :disabled="disabled"
      :testid="`${fieldTestid}-publish`"
      @update:model-value="edit({ publishInWhois: $event })"
    />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * DomainRoleContactFields: one role of a domain, the person who holds it and what they agreed to.
 * Shared by the contacts of a domain and by the contacts an order names. It owns no state: it
 * reports the whole contact after each edit. The slot stands between the role's hint and the fields.
 */
import ClientContactPersonFields from '~/components/client/ContactPersonFields.vue'
import type { ContactPerson } from '~/types/contactperson'
import type { DomainContactRole } from '~/types/domaincontactrole'
import type { DomainRoleContact } from '~/types/domainrolecontacts'

/** Props of DomainRoleContactFields. */
interface Props {
  /** The role the person holds. */
  role: DomainContactRole
  /** The contact being edited (v-model). */
  modelValue: DomainRoleContact
  /** The API's refusal of each field, by field name. */
  errors?: Partial<Record<keyof ContactPerson, string>>
  /** Disables every field. */
  disabled?: boolean
  /** `data-testid` of the role's block. */
  testid: string
  /** Prefix of the `data-testid` of the fields inside it. */
  fieldTestid: string
}

/** The props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), { errors: () => ({}), disabled: false })

/** Events of DomainRoleContactFields. */
const emit = defineEmits<{
  /** A field or an answer was edited; carries the whole contact. */
  'update:modelValue': [value: DomainRoleContact]
}>()

/**
 * Reports the contact after an edit.
 *
 * @param change - What changed.
 */
const edit = (change: Partial<DomainRoleContact>): void => {
  emit('update:modelValue', { ...props.modelValue, ...change })
}
</script>
