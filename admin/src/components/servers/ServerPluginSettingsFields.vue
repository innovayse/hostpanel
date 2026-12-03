<script setup lang="ts">
/**
 * The per-server fields the plugin of the chosen module declares, rendered from the plugin's schema.
 *
 * Reads the fields whenever the module changes and keeps what the operator types in `values` and the secrets they remove in
 * `clears`, both owned by the parent form. A stored secret never comes back from the API: its field starts empty with a
 * "kept" state, and leaving it empty keeps it.
 */
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useServersApi } from '@/composables/apis/useServersApi'
import { ServerPluginSettingKind } from '@/types/server'
import type { ServerPluginSettingDto } from '@/types/server'
import UiAlert from '@/components/ui/UiAlert.vue'
import UiField from '@/components/ui/UiField.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiLabel from '@/components/ui/UiLabel.vue'
import UiSecretField from '@/components/ui/UiSecretField.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import UiTextarea from '@/components/ui/UiTextarea.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { UiInputType } from '@/utils/ui/input'
import { UiGap } from '@/utils/ui/layout'
import { UiLabelVariant, UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'

/** Translation function. */
const { t } = useI18n()

/** The server API. */
const { getServerPluginSettings } = useServersApi()

/** Props for ServerPluginSettingsFields. */
const props = defineProps<{
  /** The module chosen on the form. */
  module: string
  /** The server being edited, or null for a new one. */
  serverId: number | null
  /** Per-field sentences of the last refused save, keyed by field name. */
  fieldErrors: Record<string, string>
}>()

/** What the operator typed, by setting key; owned by the parent form. */
const values = defineModel<Record<string, string>>('values', { required: true })

/** Keys of stored values the operator removed; owned by the parent form. */
const clears = defineModel<string[]>('clears', { required: true })

/** The fields of the module's plugin with what the server has saved. */
const settings = ref<ServerPluginSettingDto[]>([])

/** Whether the fields could not be read. */
const loadFailed = ref(false)

/**
 * Reads the fields of a module and starts each value from what is saved; a secret starts empty.
 *
 * @param module - The module chosen on the form.
 */
const load = async (module: string): Promise<void> => {
  loadFailed.value = false
  settings.value = []
  values.value = {}
  clears.value = []
  if (module === '') {
    return
  }

  try {
    const loaded = await getServerPluginSettings(module, props.serverId ?? undefined)
    settings.value = loaded
    values.value = Object.fromEntries(loaded.map(setting => [
      setting.field.key,
      setting.field.kind === ServerPluginSettingKind.Secret ? '' : (setting.value ?? ''),
    ]))
  } catch {
    loadFailed.value = true
  }
}

watch(() => props.module, module => { void load(module) }, { immediate: true })

/**
 * Sets one value; an emptied plain field that had a saved value is cleared, since blank alone means "keep".
 *
 * @param setting - The field.
 * @param value - The new text.
 */
const setValue = (setting: ServerPluginSettingDto, value: string): void => {
  values.value = { ...values.value, [setting.field.key]: value }
  const key = setting.field.key
  const shouldClear = setting.field.kind !== ServerPluginSettingKind.Secret && setting.hasValue && value.trim() === ''
  clears.value = shouldClear ? [...new Set([...clears.value, key])] : clears.value.filter(cleared => cleared !== key)
}

/**
 * Marks a stored secret removed, or keeps it again.
 *
 * @param key - The field key.
 * @param removed - Whether the stored value is removed.
 */
const setCleared = (key: string, removed: boolean): void => {
  clears.value = removed ? [...new Set([...clears.value, key])] : clears.value.filter(cleared => cleared !== key)
}
</script>

<template>
  <UiStack v-if="settings.length > 0 || loadFailed" :gap="UiGap.Sm" data-testid="server-plugin-settings">
    <UiText :size="UiTextSize.Sm" :tone="UiTextTone.Muted">{{ t('servers.serverForm.pluginSettingsTitle') }}</UiText>
    <UiAlert v-if="loadFailed" :variant="UiTone.Danger" data-testid="server-plugin-settings-error">
      {{ t('servers.serverForm.pluginSettingsLoadFailed') }}
    </UiAlert>

    <template v-for="setting in settings" :key="setting.field.key">
      <UiLabel v-if="setting.field.kind === ServerPluginSettingKind.Boolean" :variant="UiLabelVariant.Inline">
        <UiToggle
          :model-value="values[setting.field.key] === 'true'"
          :data-testid="`server-plugin-setting-${setting.field.key}`"
          @update:model-value="(on: boolean) => setValue(setting, on ? 'true' : 'false')"
        />
        {{ setting.field.label }}
      </UiLabel>

      <UiField
        v-else
        :label="setting.field.kind === ServerPluginSettingKind.Secret && setting.hasValue
          ? `${setting.field.label} ${t('servers.serverForm.blankKeep')}`
          : setting.field.label"
        :hint="setting.field.description ?? undefined"
        :error="props.fieldErrors[`pluginSettings.${setting.field.key}`]"
        :required="setting.field.required"
      >
        <template #default="{ id, invalid, describedby }">
          <UiSecretField
            v-if="setting.field.kind === ServerPluginSettingKind.Secret"
            :id="id"
            :model-value="values[setting.field.key] ?? ''"
            :has-value="setting.hasValue"
            :cleared="clears.includes(setting.field.key)"
            :invalid="invalid"
            :describedby="describedby"
            :placeholder="setting.field.placeholder ?? t('servers.serverForm.secretPlaceholder')"
            :testid="`server-plugin-setting-${setting.field.key}`"
            @update:model-value="(value: string) => setValue(setting, value)"
            @clear="setCleared(setting.field.key, true)"
            @cancel-clear="setCleared(setting.field.key, false)"
          />
          <UiSelect
            v-else-if="setting.field.kind === ServerPluginSettingKind.Select"
            :model-value="values[setting.field.key] ?? ''"
            :options="setting.field.options"
            :placeholder="setting.field.placeholder ?? setting.field.label"
            :data-testid="`server-plugin-setting-${setting.field.key}`"
            @update:model-value="(value: string) => setValue(setting, value)"
          />
          <UiTextarea
            v-else-if="setting.field.kind === ServerPluginSettingKind.Textarea"
            :id="id"
            :model-value="values[setting.field.key] ?? ''"
            :invalid="invalid"
            :aria-describedby="describedby"
            :placeholder="setting.field.placeholder ?? undefined"
            :data-testid="`server-plugin-setting-${setting.field.key}`"
            @update:model-value="(value: string) => setValue(setting, value)"
          />
          <UiInput
            v-else
            :id="id"
            :model-value="values[setting.field.key] ?? ''"
            :type="setting.field.kind === ServerPluginSettingKind.Number
              ? UiInputType.Number
              : setting.field.kind === ServerPluginSettingKind.Url ? UiInputType.Url : UiInputType.Text"
            :invalid="invalid"
            :aria-describedby="describedby"
            :placeholder="setting.field.placeholder ?? undefined"
            :data-testid="`server-plugin-setting-${setting.field.key}`"
            @update:model-value="(value: string) => setValue(setting, value)"
          />
        </template>
      </UiField>
    </template>
  </UiStack>
</template>
