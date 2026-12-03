<script setup lang="ts">
/**
 * The certificate authority account and the authority product fields of a TLS certificate product.
 *
 * The operator picks the authority account (CA server) the product orders on from the plugin servers of the product's group;
 * nothing is chosen automatically, and a stored account that is no longer in the group stays as an option so saving never drops
 * it unseen. Once that account answers the authority's products, the product is chosen from that list and its validation level,
 * coverage, most names, terms and cost are shown under it. In every other case, no account chosen, a plugin that is no
 * certificate plugin, a refused or failed read, and while nothing is known, the product id is a plain text field, so a product
 * made before the list existed keeps working. A stored product the authority no longer lists stays as an option. The id is the
 * product's package name.
 */
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import UiField from '@/components/ui/UiField.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiText from '@/components/ui/UiText.vue'
import { useCertificateCatalog } from '@/composables/useCertificateCatalog'
import { certificateCoverageLabel, certificateLevelLabel } from '@/lib/certificate'
import { joinParts } from '@/lib/format'
import { formatPlainAmount } from '@/lib/money'
import { isPluginServer } from '@/lib/servers'
import { useServersStore } from '@/stores/servers'
import type { ServerDto } from '@/types/server'
import { UiInputType } from '@/utils/ui/input'
import { UiGap } from '@/utils/ui/layout'
import type { UiSelectOption } from '@/utils/ui/select'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'

/** Translation function. */
const { t } = useI18n()

/** Props for ProductCertificateFields. */
const props = defineProps<{
  /** The servers of the product's server group; empty when the product has none. */
  servers: readonly ServerDto[]
}>()

/** The authority's product id (the product's package name); empty for none. */
const packageName = defineModel<string>('packageName', { required: true })

/** The authority account (CA server) the product orders on; null while none is chosen. */
const certificateServerId = defineModel<number | null>('certificateServerId', { required: true })

/** Servers store: the module options that tell a plugin server apart. */
const serversStore = useServersStore()

/** The account choices: the plugin servers of the group, then a stored account that is no longer one of them. */
const serverOptions = computed<UiSelectOption<number>[]>(() => {
  const options = props.servers
    .filter(server => isPluginServer(server, serversStore.moduleOptions))
    .map(server => ({ value: server.id, label: server.name }))
  const stored = certificateServerId.value
  return stored !== null && !options.some(option => option.value === stored)
    ? [...options, { value: stored, label: t('settings.productForm.certificateServerMissing', { id: stored }) }]
    : options
})

/** The select's view of the chosen account; the select has no empty value, so none chosen reads as 0. */
const serverModel = computed<number>({
  /**
   * The select's value for the chosen account.
   *
   * @returns The account id, 0 when none is chosen.
   */
  get: () => certificateServerId.value ?? 0,
  /**
   * Stores the pick.
   *
   * @param id - The chosen account id.
   */
  set: (id: number) => {
    certificateServerId.value = id > 0 ? id : null
  },
})

/** The authority's products and whether it answered; only the chosen account is asked. */
const { available, loading, products } = useCertificateCatalog(computed(() => certificateServerId.value))

/** The hint of the plain product id field: why there is no list to choose from. */
const productIdHint = computed<string>(() => {
  if (props.servers.length === 0) {
    return t('settings.productForm.certificateNeedsServerGroup')
  }
  return certificateServerId.value === null
    ? t('settings.productForm.certificateChooseServerFirst')
    : t('settings.productForm.certificateProductIdHint')
})

/** The product choices: the authority's, then the stored product when the authority no longer lists it. */
const productOptions = computed<UiSelectOption<string>[]>(() => {
  const options = products.value.map(product => ({ value: product.id, label: product.name }))
  return packageName.value !== '' && !options.some(option => option.value === packageName.value)
    ? [...options, { value: packageName.value, label: packageName.value }]
    : options
})

/** The chosen product, null when none is chosen or the authority does not list it. */
const chosen = computed(() => products.value.find(product => product.id === packageName.value) ?? null)

/** What the chosen product is, written out: level, coverage, most names, terms and cost; empty when nothing is chosen. */
const factsText = computed<string>(() => {
  const product = chosen.value
  if (product === null) {
    return ''
  }
  return joinParts([
    certificateLevelLabel(product.validationLevel),
    certificateCoverageLabel(product.coverage),
    t('settings.productForm.certificateMaxSans', { count: product.maxSans }),
    product.termsMonths.length === 0 ? null : t('settings.productForm.certificateTerms', { terms: product.termsMonths.join(', ') }),
    product.cost === null ? null : t('settings.productForm.certificateCost', { amount: formatPlainAmount(product.cost, product.currency) }),
  ])
})
</script>

<template>
  <UiField
    v-if="serverOptions.length > 0"
    :label="t('settings.productForm.certificateServer')"
    :hint="t('settings.productForm.certificateServerHint')"
  >
    <template #default="{ id }">
      <UiSelect
        :id="id"
        v-model="serverModel"
        :options="serverOptions"
        :placeholder="t('settings.productForm.selectACertificateServer')"
        data-testid="product-form-certificate-server"
      />
    </template>
  </UiField>

  <UiStack v-if="available" :gap="UiGap.Xs" data-testid="product-form-certificate">
    <UiField :label="t('settings.productForm.certificateProduct')" :hint="t('settings.productForm.certificateProductHint')">
      <template #default="{ id }">
        <UiSelect
          :id="id"
          v-model="packageName"
          :options="productOptions"
          :placeholder="t('settings.productForm.selectACertificateProduct')"
          data-testid="product-form-certificate-product"
        />
      </template>
    </UiField>
    <UiText
      v-if="factsText !== ''"
      :tone="UiTextTone.Muted"
      :size="UiTextSize.Sm"
      data-testid="product-form-certificate-facts"
    >
      {{ factsText }}
    </UiText>
  </UiStack>

  <UiField
    v-else
    :label="t('settings.productForm.certificateProductId')"
    :hint="productIdHint"
  >
    <template #default="{ id, describedby }">
      <UiInput
        :id="id"
        v-model="packageName"
        :type="UiInputType.Text"
        :aria-describedby="describedby"
        :placeholder="t('settings.productForm.certificateProductId')"
        :disabled="loading"
        maxlength="200"
        data-testid="product-form-certificate-product-id"
      />
    </template>
  </UiField>
</template>
