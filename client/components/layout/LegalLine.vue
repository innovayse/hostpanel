<template>
  <!-- Who the visitor contracts with: copyright with the legal name, then the tax identifier and registered address when set. -->
  <UiStack direction="row" wrap align="center" gap="none" class="gap-x-2 gap-y-1 text-sm" data-testid="legal-line">
    <UiText :as="UiTextTag.Span" size="sm" tone="inherit" data-testid="legal-line-name">© {{ year }} {{ legalName }}</UiText>
    <template v-if="taxId">
      <UiText :as="UiTextTag.Span" size="sm" tone="inherit" aria-hidden="true">·</UiText>
      <UiText :as="UiTextTag.Span" size="sm" tone="inherit" data-testid="legal-line-tax-id">{{ $t('legal.taxId') }} {{ taxId }}</UiText>
    </template>
    <template v-if="address">
      <UiText :as="UiTextTag.Span" size="sm" tone="inherit" aria-hidden="true">·</UiText>
      <UiText :as="UiTextTag.Span" size="sm" tone="inherit" data-testid="legal-line-address">{{ address }}</UiText>
    </template>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * LayoutLegalLine: the footer line naming the company behind the site, shared by every template's footer.
 * All three values are operator settings (legal name, tax identifier, registered address).
 */
import { UiTextTag } from '~/utils/ui/enums'
import { useLegalIdentity } from '~/composables/useLegalIdentity'

/** The operator's legal name, tax identifier and registered address. */
const { legalName, taxId, address } = useLegalIdentity()

/** Current year for the copyright. */
const year = new Date().getFullYear()
</script>
