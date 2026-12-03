<script setup lang="ts">
/**
 * The vendor product field of a licence product.
 *
 * When a server of the product's group is a licence reseller account (its plugin answers the vendor's products), the product is
 * chosen from that list and what it can be bound to is shown under it. In every other case, a group with no plugin server, a
 * plugin that is no licence plugin, a refused or failed read, and while nothing is known, the product id is a plain text field, so a
 * product made before the list existed keeps working. A stored product the vendor no longer lists stays as an option, so saving
 * never drops it unseen. A licence product has no package, image or location.
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import UiField from '@/components/ui/UiField.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { useLicenceCatalog } from '@/composables/useLicenceCatalog'
import { licenceBindingKindLabel } from '@/lib/licence'
import type { ServerDto } from '@/types/server'
import { UiInputType } from '@/utils/ui/input'
import { UiGap } from '@/utils/ui/layout'
import type { UiSelectOption } from '@/utils/ui/select'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'

/** Translation function. */
const { t } = useI18n()

/** Props for ProductLicenceFields. */
const props = defineProps<{
  /** The servers of the product's server group; empty when the product has none. */
  servers: readonly ServerDto[]
}>()

/** The vendor's product id; empty for none. */
const licenceProductId = defineModel<string>('licenceProductId', { required: true })

/** The vendor's products and whether it answered. */
const { available, loading, products } = useLicenceCatalog(computed(() => props.servers))

/** The product choices: the vendor's, then the stored product when the vendor no longer lists it. */
const productOptions = computed<UiSelectOption<string>[]>(() => {
  const options = products.value.map(product => ({ value: product.id, label: product.name }))
  return licenceProductId.value !== '' && !options.some(option => option.value === licenceProductId.value)
    ? [...options, { value: licenceProductId.value, label: licenceProductId.value }]
    : options
})

/** What the chosen product can be bound to, written out; empty when no product is chosen or the vendor does not list it. */
const bindingsText = computed<string>(() => {
  const chosen = products.value.find(product => product.id === licenceProductId.value)
  return chosen === undefined ? '' : chosen.bindings.map(licenceBindingKindLabel).join(', ')
})
</script>

<template>
  <UiStack v-if="available" :gap="UiGap.Xs" data-testid="product-form-licence">
    <UiField :label="t('settings.productForm.licenceProduct')" :hint="t('settings.productForm.licenceProductHint')">
      <template #default="{ id }">
        <UiSelect
          :id="id"
          v-model="licenceProductId"
          :options="productOptions"
          :placeholder="t('settings.productForm.selectALicenceProduct')"
          data-testid="product-form-licence-product"
        />
      </template>
    </UiField>
    <UiText
      v-if="bindingsText !== ''"
      :tone="UiTextTone.Muted"
      :size="UiTextSize.Sm"
      data-testid="product-form-licence-bindings"
    >
      {{ t('settings.productForm.licenceBindings', { kinds: bindingsText }) }}
    </UiText>
  </UiStack>

  <UiField
    v-else
    :label="t('settings.productForm.licenceProductId')"
    :hint="servers.length === 0 ? t('settings.productForm.licenceNeedsServerGroup') : t('settings.productForm.licenceProductIdHint')"
  >
    <template #default="{ id, describedby }">
      <UiInput
        :id="id"
        v-model="licenceProductId"
        :type="UiInputType.Text"
        :aria-describedby="describedby"
        :placeholder="t('settings.productForm.licenceProductId')"
        :disabled="loading"
        maxlength="200"
        data-testid="product-form-licence-product-id"
      />
    </template>
  </UiField>
</template>
