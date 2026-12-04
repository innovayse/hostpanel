<template>
  <UiCard v-if="visible" data-testid="external-logins-card">
    <UiCardHeader :title="$t('client.externalLogin.title')" :description="$t('client.externalLogin.subtitle')" />

    <UiStack gap="md">
      <UiAlert v-if="success" variant="success" data-testid="external-logins-success">{{ success }}</UiAlert>
      <UiAlert v-if="failure || error" variant="error" data-testid="external-logins-error">{{ failure || error }}</UiAlert>

      <UiList v-if="logins.length" list-style="divided">
        <UiListItem v-for="login in logins" :key="login.providerKey">
          <UiStack direction="row" align="center" justify="between" gap="sm" wrap class="py-2" :data-testid="`external-login-${login.providerKey}`">
            <UiStack gap="none">
              <UiText size="sm" weight="medium">{{ login.displayName }}</UiText>
              <UiText v-if="login.email" size="xs" tone="subtle">{{ login.email }}</UiText>
              <UiText size="xs" tone="subtle">
                {{ $t('client.externalLogin.linkedOn', { date: formatDate(login.linkedAt) }) }}
              </UiText>
            </UiStack>
            <UiButton
              size="sm"
              variant="outline"
              :loading="busyKey === login.providerKey"
              :disabled="isLastMethod || busyKey !== ''"
              :aria-label="$t('client.externalLogin.unlinkLabel', { provider: login.displayName })"
              :data-testid="`external-login-unlink-${login.providerKey}`"
              @click="onUnlink(login.providerKey)"
            >
              <Unlink :size="13" :stroke-width="2" class="mr-1" />
              {{ $t('client.externalLogin.unlink') }}
            </UiButton>
          </UiStack>
        </UiListItem>
      </UiList>
      <UiText v-if="isLastMethod" size="xs" tone="muted" data-testid="external-logins-last-hint">
        {{ $t('client.externalLogin.lastMethodHint') }}
      </UiText>

      <UiStack v-if="unlinkedProviders.length" gap="sm" data-testid="external-logins-available">
        <UiText size="sm" weight="medium">{{ $t('client.externalLogin.available') }}</UiText>
        <UiStack direction="row" gap="sm" wrap>
          <UiButton
            v-for="provider in unlinkedProviders"
            :key="provider.providerKey"
            size="sm"
            variant="subtle"
            :loading="busyKey === provider.providerKey"
            :disabled="busyKey !== ''"
            :data-testid="`external-login-link-${provider.providerKey}`"
            @click="onLink(provider.providerKey)"
          >
            <UiImage
              v-if="provider.iconUrl"
              :src="iconSrc(provider.providerKey)"
              alt=""
              :width="16"
              :height="16"
              fit="contain"
              unoptimised
              class="mr-2 h-4 w-4"
            />
            {{ $t('client.externalLogin.link', { provider: provider.displayName }) }}
          </UiButton>
        </UiStack>
      </UiStack>
    </UiStack>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * ExternalLoginsCard: the external sign-ins linked to the account, each with an Unlink button, and
 * the offered providers not yet linked, each with a Link button.
 *
 * Shown only when there is at least one provider or one linked login. Unlinking is disabled, with
 * a hint, when it is the last way to sign in. On return from a link round trip the page's
 * `externalLinked` / `externalError` query becomes a message and is removed from the address.
 *
 * @module components/account/ExternalLoginsCard
 */

import { Unlink } from 'lucide-vue-next'
import { storeToRefs } from 'pinia'
import { EXTERNAL_ERROR_QUERY, EXTERNAL_LINKED_QUERY } from '~/constants/externalSignIn'
import { useExternalLoginStore } from '~/stores/externallogin'
import { ActionOutcome } from '~/types/actionoutcome'
import { externalErrorKey } from '~/utils/externalSignIn'
import { formatDate } from '~/utils/formatDate'

/** Translator for the messages. */
const { t } = useI18n()
/** The current route, read for the round trip's result and the path to come back to. */
const route = useRoute()
/** The router, used to drop the result from the address. */
const router = useRouter()

/** The external sign-in store. */
const store = useExternalLoginStore()
/** The state the card renders. */
const { providers, logins, busyKey, error, isLastMethod, unlinkedProviders } = storeToRefs(store)

/** The sentence for a link that succeeded; empty when none. */
const success = ref('')
/** The sentence for a link or sign-in the provider round trip refused; empty when none. */
const failure = ref('')

/** Whether the card has anything to show. */
const visible = computed<boolean>(() => providers.value.length > 0 || logins.value.length > 0)

/**
 * The address of a provider's icon on this site.
 *
 * @param providerKey - Key of the provider.
 * @returns The portal's proxy path for the icon.
 */
const iconSrc = (providerKey: string): string => `/api/portal/auth/external/${encodeURIComponent(providerKey)}/icon`

/**
 * The path of this page without the round trip's result, which the link comes back to.
 *
 * @returns A local path with its other query parameters kept.
 */
const currentPath = (): string => {
  const rest = Object.entries(route.query)
    .filter(([key]) => key !== EXTERNAL_ERROR_QUERY && key !== EXTERNAL_LINKED_QUERY)
    .flatMap(([key, value]) => (Array.isArray(value) ? value : [value]).map(item => [key, String(item ?? '')]))
  const query = new URLSearchParams(rest).toString()
  return query ? `${route.path}?${query}` : route.path
}

/**
 * Starts linking a provider.
 *
 * @param providerKey - Key of the provider.
 * @returns Resolves when the start call has ended.
 */
const onLink = async (providerKey: string): Promise<void> => {
  success.value = ''
  failure.value = ''
  await store.link(providerKey, currentPath())
}

/**
 * Unlinks a login.
 *
 * @param providerKey - Key of the provider.
 * @returns Resolves when the call has ended.
 */
const onUnlink = async (providerKey: string): Promise<void> => {
  success.value = ''
  failure.value = ''
  if (await store.unlink(providerKey) === ActionOutcome.Succeeded) {
    success.value = t('client.externalLogin.unlinked')
  }
}

onMounted(async () => {
  const linked = route.query[EXTERNAL_LINKED_QUERY]
  const code = route.query[EXTERNAL_ERROR_QUERY]
  await Promise.all([store.loadProviders(), store.loadLogins()])
  if (linked === undefined && code === undefined) {
    return
  }
  if (code !== undefined) {
    failure.value = t(externalErrorKey(Array.isArray(code) ? code[0] : code))
  } else {
    success.value = t('client.externalLogin.linked')
  }
  // The result has been shown; a reload must not show it again.
  const rest = Object.fromEntries(
    Object.entries(route.query).filter(([key]) => key !== EXTERNAL_ERROR_QUERY && key !== EXTERNAL_LINKED_QUERY)
  )
  await router.replace({ query: rest })
})
</script>
