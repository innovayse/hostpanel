<script setup lang="ts">
/**
 * The editor of the storefront's contact channels: a list of entries the operator adds to, reorders and removes
 * from, each with a label, a generic icon, an address and an optional hint.
 *
 * The setting stores the list as JSON text; this field reads it into entries, edits them and writes the text
 * back into the draft, so the page's save bar counts and saves it like any other field. Each entry is checked
 * as it is typed against the same rules the API enforces (`@/lib/contactChannels`); a problem is shown under
 * the entry and the API stays the authority on save. The panel names no service: the operator writes the label,
 * and any text meant to be prefilled in a chat belongs inside the address the service gives them.
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import SettingNotSeeded from '@/components/settings/SettingNotSeeded.vue'
import SettingOutcome from '@/components/settings/SettingOutcome.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiIcon from '@/components/ui/UiIcon.vue'
import UiIconButton from '@/components/ui/UiIconButton.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import type { SettingDraft } from '@/composables/useSettingDraft'
import { Icon } from '@/lib/icons'
import { CONTACT_CHANNEL_ICON_MARKUP } from '@/lib/contactChannelIcons'
import {
  CONTACT_CHANNEL_HINT_MAX_LENGTH,
  CONTACT_CHANNEL_ICONS,
  CONTACT_CHANNEL_LABEL_MAX_LENGTH,
  CONTACT_CHANNEL_MAX_ENTRIES,
  CONTACT_CHANNEL_URL_MAX_LENGTH,
  ContactChannelIcon,
  contactChannelProblems,
  parseContactChannels,
  serializeContactChannels,
} from '@/lib/contactChannels'
import type { ContactChannelEntry } from '@/lib/contactChannels'
import { UiActionKind } from '@/utils/ui/actions'
import { UiButtonVariant } from '@/utils/ui/button'
import { UiAlignItems, UiDirection, UiGap } from '@/utils/ui/layout'
import { UiSize } from '@/utils/ui/size'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'

const { t } = useI18n()

/** Props for ContactChannelsField. */
const props = defineProps<{
  /** The draft of the `portal.contact.channels` row. */
  draft: SettingDraft
  /** Settings key the field edits, named in the warning when the row is missing. */
  settingKey: string
  /** Environment variable the portal falls back to until the row exists. */
  envName: string
  /** Prefix of the test ids: `<testid>-add`, and `<testid>-<index>-label`, `-icon`, `-url`, `-hint`, `-up`, `-down`, `-remove`. */
  testid: string
}>()

/** The draft's text, which the field edits in place; read through a computed so a replaced draft is followed. */
const text = computed(() => props.draft.value)

/** The entries the draft holds, in order. */
const entries = computed<ContactChannelEntry[]>(() => parseContactChannels(text.value.value))

/** The options of the icon picker. */
const iconOptions = computed(() => CONTACT_CHANNEL_ICONS.map((icon) => ({
  value: icon,
  label: t(`settings.storefrontContent.contactChannels.icons.${icon}`),
})))

/** Whether another entry may be added. */
const canAdd = computed<boolean>(() => entries.value.length < CONTACT_CHANNEL_MAX_ENTRIES)

/**
 * Writes the entries back into the draft.
 *
 * @param next - The entries in their new order.
 */
const write = (next: ContactChannelEntry[]): void => {
  text.value.value = serializeContactChannels(next)
}

/**
 * Changes one field of one entry.
 *
 * @param index - The entry's position.
 * @param patch - The fields to replace.
 */
const update = (index: number, patch: Partial<ContactChannelEntry>): void => {
  write(entries.value.map((entry, position) => (position === index ? { ...entry, ...patch } : entry)))
}

/**
 * Reads what an input emitted as text.
 *
 * @param value - The input's model value.
 * @returns The text; empty when the input emitted nothing.
 */
const textOf = (value: string | number | null | undefined): string => String(value ?? '')

/** Appends an empty entry. */
const add = (): void => {
  write([...entries.value, { label: '', icon: ContactChannelIcon.Chat, url: '', hint: '' }])
}

/**
 * Removes one entry.
 *
 * @param index - The entry's position.
 */
const remove = (index: number): void => {
  write(entries.value.filter((_, position) => position !== index))
}

/**
 * Moves one entry one place up or down.
 *
 * @param index - The entry's position.
 * @param step - `-1` to move it up, `1` to move it down.
 */
const move = (index: number, step: -1 | 1): void => {
  const target = index + step
  if (target < 0 || target >= entries.value.length) {
    return
  }
  const next = [...entries.value]
  const [moved] = next.splice(index, 1)
  if (moved === undefined) {
    return
  }
  next.splice(target, 0, moved)
  write(next)
}

/**
 * The sentences under an entry that breaks a rule.
 *
 * @param entry - The entry.
 * @returns One sentence per problem; none for a valid entry and for a row nothing has been typed into yet.
 */
const problemsOf = (entry: ContactChannelEntry): string[] =>
  entry.label === '' && entry.url === '' && entry.hint === ''
    ? []
    : contactChannelProblems(entry).map((problem) => t(`settings.storefrontContent.contactChannels.problems.${problem}`))
</script>

<template>
  <SettingNotSeeded v-if="!draft.setting.value" :setting-key="settingKey" :env-name="envName" />
  <UiStack v-else :gap="UiGap.Sm" class="col-span-full" :data-testid="testid">
    <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">
      {{ t('settings.storefrontContent.contactChannels.description', { max: CONTACT_CHANNEL_MAX_ENTRIES }) }}
    </UiText>

    <UiText v-if="entries.length === 0" :tone="UiTextTone.Muted" :size="UiTextSize.Sm" :data-testid="`${testid}-empty`">
      {{ t('settings.storefrontContent.contactChannels.empty') }}
    </UiText>

    <UiStack
      v-for="(entry, index) in entries"
      :key="index"
      :gap="UiGap.Sm"
      class="rounded-lg border border-border p-3"
      :data-testid="`${testid}-${index}`"
    >
      <UiStack :direction="UiDirection.Row" :align="UiAlignItems.End" wrap>
        <UiStack :gap="UiGap.None" class="min-w-48 flex-1">
          <UiInput
            :model-value="entry.label"
            :label="t('settings.storefrontContent.contactChannels.label')"
            :placeholder="t('settings.storefrontContent.contactChannels.labelHint')"
            :maxlength="CONTACT_CHANNEL_LABEL_MAX_LENGTH"
            :data-testid="`${testid}-${index}-label`"
            @update:model-value="update(index, { label: textOf($event) })"
          />
        </UiStack>
        <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :gap="UiGap.Xs">
          <UiIcon :markup="CONTACT_CHANNEL_ICON_MARKUP[entry.icon]" :size="UiSize.Md" />
          <UiSelect
            :model-value="entry.icon"
            :options="iconOptions"
            :aria-label="t('settings.storefrontContent.contactChannels.icon')"
            :placeholder="t('settings.storefrontContent.contactChannels.icon')"
            class="min-w-40"
            :data-testid="`${testid}-${index}-icon`"
            @update:model-value="update(index, { icon: $event })"
          />
        </UiStack>
      </UiStack>

      <UiInput
        :model-value="entry.url"
        :label="t('settings.storefrontContent.contactChannels.url')"
        :placeholder="t('settings.storefrontContent.contactChannels.urlHint')"
        :maxlength="CONTACT_CHANNEL_URL_MAX_LENGTH"
        :data-testid="`${testid}-${index}-url`"
        @update:model-value="update(index, { url: textOf($event) })"
      />

      <UiInput
        :model-value="entry.hint"
        :label="t('settings.storefrontContent.contactChannels.hint')"
        :placeholder="t('settings.storefrontContent.contactChannels.hintHint')"
        :maxlength="CONTACT_CHANNEL_HINT_MAX_LENGTH"
        :data-testid="`${testid}-${index}-hint`"
        @update:model-value="update(index, { hint: textOf($event) })"
      />

      <UiText
        v-for="problem in problemsOf(entry)"
        :key="problem"
        :tone="UiTextTone.Danger"
        :size="UiTextSize.Sm"
        :data-testid="`${testid}-${index}-problem`"
      >
        {{ problem }}
      </UiText>

      <UiStack :direction="UiDirection.Row" :gap="UiGap.Xs">
        <UiIconButton
          :label="t('settings.storefrontContent.contactChannels.moveUp')"
          :variant="UiButtonVariant.Ghost"
          :size="UiSize.Sm"
          :disabled="index === 0"
          :data-testid="`${testid}-${index}-up`"
          @click="move(index, -1)"
        >
          <UiIcon :markup="Icon.ArrowUp" :size="UiSize.Sm" />
        </UiIconButton>
        <UiIconButton
          :label="t('settings.storefrontContent.contactChannels.moveDown')"
          :variant="UiButtonVariant.Ghost"
          :size="UiSize.Sm"
          :disabled="index === entries.length - 1"
          :data-testid="`${testid}-${index}-down`"
          @click="move(index, 1)"
        >
          <UiIcon :markup="Icon.ArrowDown" :size="UiSize.Sm" />
        </UiIconButton>
        <UiIconButton
          :label="t('settings.storefrontContent.contactChannels.remove')"
          :variant="UiButtonVariant.Ghost"
          :size="UiSize.Sm"
          :data-testid="`${testid}-${index}-remove`"
          @click="remove(index)"
        >
          <UiIcon :markup="Icon.Trash" :size="UiSize.Sm" />
        </UiIconButton>
      </UiStack>
    </UiStack>

    <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" wrap>
      <UiButton
        :action="UiActionKind.AddRow"
        :size="UiSize.Sm"
        :variant="UiButtonVariant.Secondary"
        :disabled="!canAdd"
        :data-testid="`${testid}-add`"
        @click="add"
      >
        {{ t('settings.storefrontContent.contactChannels.add') }}
      </UiButton>
      <UiText v-if="!canAdd" :tone="UiTextTone.Muted" :size="UiTextSize.Sm">
        {{ t('settings.storefrontContent.contactChannels.full', { max: CONTACT_CHANNEL_MAX_ENTRIES }) }}
      </UiText>
    </UiStack>

    <SettingOutcome :outcome="draft.outcome.value" />
  </UiStack>
</template>
