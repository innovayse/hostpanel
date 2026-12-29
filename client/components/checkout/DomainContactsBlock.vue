<template>
  <UiStack gap="md" :data-testid="testid">
    <UiStack gap="xs">
      <UiHeading :level="3" size="subsection">{{ $t('checkout.domainContacts.title') }}</UiHeading>
      <UiText size="sm" tone="muted">{{ $t('checkout.domainContacts.hint') }}</UiText>
    </UiStack>

    <UiStack direction="row" wrap gap="lg">
      <UiRadio
        v-for="option in options"
        :key="option.value"
        :name="groupName"
        :value="option.value"
        :label="option.label"
        :model-value="selection.choice"
        :disabled="disabled || locked"
        :testid="`${testid}-${option.value}`"
        @update:model-value="emit('update:selection', { ...selection, choice: option.value })"
      />
    </UiStack>

    <UiAlert v-if="locked" variant="info" :data-testid="`${testid}-locked`">
      {{ $t('checkout.domainContacts.locked') }}
    </UiAlert>

    <template v-else-if="showsFields">
      <DomainRoleContactFields
        v-for="role in ROLES"
        :key="role"
        :role="role"
        :model-value="domainContactOf(selection, role, owner)"
        :errors="errorsOf(role)"
        :disabled="disabled"
        :testid="`${testid}-${role}`"
        :field-testid="`${testid}-${role}`"
        @update:model-value="edit(role, $event)"
      />
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * DomainContactsBlock: who holds the administrative, technical and financial role of the domains an
 * order registers or transfers in, shared by both checkout templates and the domain transfer. The
 * account owner holds all three unless people are named. The fields show for named people and for
 * any refusal of one of theirs. It owns no state: the choice is the parent's.
 */
import { computed, useId } from 'vue'
import DomainRoleContactFields from '~/components/client/domains/DomainRoleContactFields.vue'
import type { ContactPerson } from '~/types/contactperson'
import { DomainContactRole } from '~/types/domaincontactrole'
import { DomainRolesChoice } from '~/types/domainroleschoice'
import type { DomainRolesSelection } from '~/types/domainrolesselection'
import type { DomainRoleContact } from '~/types/domainrolecontacts'
import { personErrors } from '~/utils/contactPerson'
import { domainContactOf } from '~/utils/orderDomainContacts'

/** Props of DomainContactsBlock. */
interface Props {
  /** The choice and what was typed (v-model:selection). */
  selection: DomainRolesSelection
  /** The account owner's details, which every role starts from. */
  owner: ContactPerson
  /** Every field the API refused, by its path such as `domainContacts.technical.phone`. */
  errors?: Record<string, string>
  /** Disables the choice and the fields. */
  disabled?: boolean
  /** Whether the order is already placed, so its contacts are changed on the domain instead. */
  locked?: boolean
  /** `data-testid` of the block and the prefix of those inside it. */
  testid?: string
}

/** The props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  errors: () => ({}),
  disabled: false,
  locked: false,
  testid: 'domain-contacts',
})

/** Events of DomainContactsBlock. */
const emit = defineEmits<{
  /** The reader chose who holds the roles or edited a contact; carries the whole selection. */
  'update:selection': [value: DomainRolesSelection]
}>()

/** Translates a key into the active locale. */
const { t } = useI18n()

/** The radio group's name, unique per block on a page. */
const groupName = useId()

/** The roles in the order they are shown. */
const ROLES = Object.values(DomainContactRole)

/** The two choices. */
const options = computed(() => [
  { value: DomainRolesChoice.Owner, label: t('checkout.domainContacts.owner') },
  { value: DomainRolesChoice.Named, label: t('checkout.domainContacts.named') },
])

/**
 * The refusals of one role's contact.
 *
 * @param role - The role.
 * @returns The refusals by field name.
 */
const errorsOf = (role: DomainContactRole) => personErrors(props.errors, `domainContacts.${role}`)

/** Whether the contacts are on screen. */
const showsFields = computed(() =>
  props.selection.choice === DomainRolesChoice.Named
  || ROLES.some(role => Object.keys(errorsOf(role)).length > 0))

/**
 * Reports an edit of one role; a contact typed after a refusal of the owner's details is a named one.
 *
 * @param role - The role.
 * @param contact - The contact after the edit.
 */
const edit = (role: DomainContactRole, contact: DomainRoleContact): void => {
  emit('update:selection', { choice: DomainRolesChoice.Named, named: { ...props.selection.named, [role]: contact } })
}
</script>
