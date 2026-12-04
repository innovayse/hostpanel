<script setup lang="ts">
/**
 * The package, image, rebuild image and location fields of a hosting or virtual server product.
 *
 * When a server of the product's group stands on a virtual server platform (its plugin answers the plans and images), the
 * package is chosen from the platform's plans, the image the server is created from from its images, and the images a client
 * may rebuild from are ticked (none ticked allows every image the platform lists). In every other case, a group with no plugin
 * server, a plugin that is no virtual server platform, a refused or failed read, and while nothing is known, the package is the
 * plain text field it always was, so a product made before plans were chosen keeps working. A stored plan or image the platform
 * no longer lists stays as an option, so saving never drops it unseen.
 *
 * When the platform lists locations, the ones a server may be created in are ticked: none leaves the location to the platform, one
 * fixes it, and several let the client choose at order time. When a location says which plans it offers, the plan choices are the
 * ones every ticked location offers, and a location that does not offer the chosen plan cannot be ticked.
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import UiCheckbox from '@/components/ui/UiCheckbox.vue'
import UiField from '@/components/ui/UiField.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import { useVirtualServerCatalog } from '@/composables/useVirtualServerCatalog'
import { virtualServerPlanLabel } from '@/lib/servers'
import type { ServerDto } from '@/types/server'
import { UiInputType } from '@/utils/ui/input'
import { UiAlignItems, UiDirection, UiGap, UiJustify } from '@/utils/ui/layout'
import type { UiSelectOption } from '@/utils/ui/select'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'

/** Translation function and the locale the sizes are written in. */
const { t, locale } = useI18n()

/** Props for ProductVirtualServerFields. */
const props = defineProps<{
  /** The servers of the product's server group; empty when the product has none. */
  servers: readonly ServerDto[]
}>()

/** The package (a hosting package, or a plan of a virtual server platform). */
const packageName = defineModel<string>('packageName', { required: true })

/** The image a virtual server is created from; empty for none. */
const imageId = defineModel<string>('imageId', { required: true })

/** The images a client may rebuild from; empty allows every image the platform lists. */
const rebuildImageIds = defineModel<string[]>('rebuildImageIds', { required: true })

/** The locations a server may be created in: none for the platform's default, one fixed, several for the client to choose. */
const locationIds = defineModel<string[]>('locationIds', { required: true })

/** Whether a client may cut the power of the server at once, without a guest shutdown. */
const allowClientForcePowerOff = defineModel<boolean>('allowClientForcePowerOff', { required: true })

/** The platform's plans, images and locations, and whether it answered. */
const { available, loading, plans, images, locations } = useVirtualServerCatalog(computed(() => props.servers))

/**
 * Tells whether a location offers a plan: it does when the platform names no plans for it, or names this one.
 *
 * @param location - The location.
 * @param location.availablePlans - The plans the location offers, or null for every plan.
 * @param plan - The plan name.
 * @returns True when the plan can be created there.
 */
const offersPlan = (location: { availablePlans: string[] | null }, plan: string): boolean =>
  location.availablePlans === null || location.availablePlans.includes(plan)

/** The platform's locations that are ticked; a stored one the platform no longer lists says nothing about plans. */
const tickedLocations = computed(() => locations.value.filter(location => locationIds.value.includes(location.id)))

/** The plan choices: the platform's that every ticked location offers, then the stored plan when it is not among them. */
const planOptions = computed<UiSelectOption<string>[]>(() => {
  const options = plans.value
    .filter(plan => tickedLocations.value.every(location => offersPlan(location, plan.name)))
    .map(plan => ({ value: plan.name, label: virtualServerPlanLabel(plan, locale.value) }))
  return packageName.value !== '' && !options.some(option => option.value === packageName.value)
    ? [...options, { value: packageName.value, label: packageName.value }]
    : options
})

/** The image choices: "none", the platform's images, then the stored image when the platform no longer lists it. */
const imageOptions = computed<UiSelectOption<string>[]>(() => {
  const options: UiSelectOption<string>[] = [
    { value: '', label: t('settings.productForm.noImage'), muted: true },
    ...images.value.map(image => ({ value: image.id, label: image.name })),
  ]
  return imageId.value !== '' && !options.some(option => option.value === imageId.value)
    ? [...options, { value: imageId.value, label: imageId.value }]
    : options
})

/** The images to tick: the platform's, then the stored ones the platform no longer lists. */
const rebuildChoices = computed<{ id: string; name: string }[]>(() => {
  const known = images.value.map(image => ({ id: image.id, name: image.name }))
  const missing = rebuildImageIds.value.filter(id => !known.some(image => image.id === id)).map(id => ({ id, name: id }))
  return [...known, ...missing]
})

/** The locations to tick: the platform's, then the stored ones the platform no longer lists; each says whether it can be ticked. */
const locationChoices = computed<{ id: string; name: string; disabled: boolean }[]>(() => {
  const known = locations.value.map(location => ({
    id: location.id,
    name: [location.name, location.city, location.countryCode].filter(Boolean).join(', '),
    disabled: packageName.value !== '' && !locationIds.value.includes(location.id) && !offersPlan(location, packageName.value),
  }))
  const missing = locationIds.value
    .filter(id => !known.some(location => location.id === id))
    .map(id => ({ id, name: id, disabled: false }))
  return [...known, ...missing]
})

/**
 * Ticks or unticks one location.
 *
 * @param id - The location id.
 * @param checked - Whether a server may be created there.
 */
const setLocation = (id: string, checked: boolean): void => {
  locationIds.value = checked
    ? [...locationIds.value.filter(existing => existing !== id), id]
    : locationIds.value.filter(existing => existing !== id)
}

/**
 * Ticks or unticks one image of the rebuild list.
 *
 * @param id - The image id.
 * @param checked - Whether a client may rebuild from it.
 */
const setRebuildImage = (id: string, checked: boolean): void => {
  rebuildImageIds.value = checked
    ? [...rebuildImageIds.value.filter(existing => existing !== id), id]
    : rebuildImageIds.value.filter(existing => existing !== id)
}
</script>

<template>
  <UiStack v-if="available" :gap="UiGap.Md" data-testid="product-form-virtual-server">
    <UiField :label="t('settings.productForm.plan')" :hint="t('settings.productForm.planHint')">
      <template #default="{ id }">
        <UiSelect
          :id="id"
          v-model="packageName"
          :options="planOptions"
          :placeholder="t('settings.productForm.selectAPlan')"
          data-testid="product-form-plan"
        />
      </template>
    </UiField>

    <UiField :label="t('settings.productForm.image')" :hint="t('settings.productForm.imageHint')">
      <template #default="{ id }">
        <UiSelect
          :id="id"
          v-model="imageId"
          :options="imageOptions"
          :placeholder="t('settings.productForm.noImage')"
          data-testid="product-form-image"
        />
      </template>
    </UiField>

    <UiField :label="t('settings.productForm.rebuildImages')" :hint="t('settings.productForm.rebuildImagesHint')">
      <UiStack :gap="UiGap.Xs" data-testid="product-form-rebuild-images">
        <UiStack
          v-for="image in rebuildChoices"
          :key="image.id"
          :direction="UiDirection.Row"
          :gap="UiGap.Sm"
        >
          <UiCheckbox
            :model-value="rebuildImageIds.includes(image.id)"
            :aria-label="image.name"
            :data-testid="`product-form-rebuild-image-${image.id}`"
            @update:model-value="setRebuildImage(image.id, $event)"
          />
          <UiText :size="UiTextSize.Sm">{{ image.name }}</UiText>
        </UiStack>
      </UiStack>
    </UiField>

    <UiField
      v-if="locationChoices.length > 0"
      :label="t('settings.productForm.locations')"
      :hint="t('settings.productForm.locationsHint')"
    >
      <UiStack :gap="UiGap.Xs" data-testid="product-form-locations">
        <UiStack
          v-for="location in locationChoices"
          :key="location.id"
          :direction="UiDirection.Row"
          :gap="UiGap.Sm"
        >
          <UiCheckbox
            :model-value="locationIds.includes(location.id)"
            :aria-label="location.name"
            :disabled="location.disabled"
            :data-testid="`product-form-location-${location.id}`"
            @update:model-value="setLocation(location.id, $event)"
          />
          <UiText :size="UiTextSize.Sm">{{ location.name }}</UiText>
        </UiStack>
      </UiStack>
    </UiField>

    <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
      <UiStack :gap="UiGap.Xs">
        <UiText :size="UiTextSize.Md">{{ t('settings.productForm.allowClientForcePowerOff') }}</UiText>
        <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.allowClientForcePowerOffHint') }}</UiText>
      </UiStack>
      <UiToggle v-model="allowClientForcePowerOff" data-testid="product-form-allow-client-force-power-off" />
    </UiStack>
  </UiStack>

  <UiField v-else :label="t('settings.productForm.packageName')" :hint="t('settings.productForm.hostingPackageNameUsedFor')">
    <template #default="{ id, describedby }">
      <UiInput
        :id="id"
        v-model="packageName"
        :type="UiInputType.Text"
        :aria-describedby="describedby"
        :disabled="loading"
        :placeholder="t('settings.productForm.eGStarterProBusiness')"
        data-testid="product-form-package"
      />
    </template>
  </UiField>
</template>
