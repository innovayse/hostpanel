<template>
  <UiStack v-if="providers.length" gap="md" class="mt-6" data-testid="external-sign-in">
    <UiStack direction="row" align="center" gap="sm" data-testid="external-sign-in-divider">
      <UiDivider class="flex-1" />
      <UiText size="xs" tone="muted">{{ $t('client.externalLogin.or') }}</UiText>
      <UiDivider class="flex-1" />
    </UiStack>
    <UiButton
      v-for="provider in providers"
      :key="provider.providerKey"
      variant="outline"
      size="lg"
      full-width
      :loading="busyKey === provider.providerKey"
      :disabled="busyKey !== ''"
      :data-testid="`external-sign-in-${provider.providerKey}`"
      @click="onSignIn(provider.providerKey)"
    >
      <UiImage
        v-if="provider.iconUrl"
        :src="iconSrc(provider.providerKey)"
        alt=""
        :width="20"
        :height="20"
        fit="contain"
        unoptimised
        class="mr-3 h-5 w-5"
      />
      {{ $t('client.externalLogin.continueWith', { provider: provider.displayName }) }}
    </UiButton>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * ExternalSignIn: one "Continue with {provider}" button per identity provider the operator offers.
 *
 * Renders nothing, divider included, while the list is empty or its read failed. A click asks the
 * API where to authenticate and hands the browser over; a refusal is kept in the store's `error`.
 *
 * @module components/client/ExternalSignIn
 */

import { storeToRefs } from 'pinia'
import { useExternalLoginStore } from '~/stores/externallogin'

/** Props of {@link ExternalSignIn}. */
interface Props {
  /** Local path to come back to after signing in; null for the default landing page. */
  returnPath?: string | null
}

/** The props. */
const props = withDefaults(defineProps<Props>(), { returnPath: null })

/** The external sign-in store. */
const store = useExternalLoginStore()

/** The offered providers and the key of the one being started. */
const { providers, busyKey } = storeToRefs(store)

/**
 * The address of a provider's icon on this site.
 *
 * @param providerKey - Key of the provider.
 * @returns The portal's proxy path for the icon.
 */
const iconSrc = (providerKey: string): string => `/api/portal/auth/external/${encodeURIComponent(providerKey)}/icon`

/**
 * Starts a sign-in with a provider.
 *
 * @param providerKey - Key of the provider.
 * @returns Resolves when the start call has ended.
 */
const onSignIn = async (providerKey: string): Promise<void> => {
  await store.signIn(providerKey, props.returnPath)
}

onMounted(() => {
  void store.loadProviders()
})
</script>
