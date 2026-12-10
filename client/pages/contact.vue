<template>
  <UiStack gap="none" class="rd-page" data-testid="contact-page">
    <!-- Hero Section -->
    <MarketingPageHero
      :badge="t('contact.hero.badge')"
      :title="t('contact.hero.title')"
      :highlight="t('contact.hero.titleHighlight')"
      :subtitle="t('contact.hero.subtitle')"
    />

    <!-- Contact Section -->
    <UiSection padding="md">
      <!-- The info column comes first in the DOM so it leads on phones; `reverse` puts the form on the left from `lg` up. -->
      <UiSplit reverse gap="xl" class="w-full">
        <!-- Right: Contact Info -->
        <template #start>
          <UiStack gap="lg" class="w-full min-w-0">
            <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ t('rdHome.contact.channelsEyebrow') }}</UiText>

            <!-- Nothing published yet: say so instead of an empty column -->
            <UiEmptyState
              v-if="!address && !contactEmail && !contactPhone && !workingHours && !channels.length && !mapSrc"
              :icon="Mail"
              :title="t('contact.info.contactMethods.title')"
              :description="t('rdHome.contact.empty')"
              class="rd-card"
              data-testid="contact-info-empty"
            />

            <!-- Office Info Card -->
            <UiScrollReveal v-if="address" :step="0">
            <UiCard tone="bare" class="rd-card rd-lift" data-testid="contact-office">
              <UiStack direction="row" align="start" gap="md">
                <UiTile
                  :icon="Building2"
                  size="xl"
                  class="border border-primary-500/20 bg-primary-500/10 text-text-accent [.tpl-classic_&]:rounded-md [.tpl-classic_&]:border [.tpl-classic_&]:border-classic-border [.tpl-classic_&]:bg-classic-brand-soft [.tpl-classic_&]:text-classic-brand"
                />
                <UiStack gap="none">
                  <UiHeading :level="3" class="mb-1">
                    {{ t('contact.info.officeAddress.title') }}
                  </UiHeading>
                  <UiText size="sm" tone="muted" class="whitespace-pre-line leading-relaxed" data-testid="contact-address">
                    {{ address }}
                  </UiText>
                </UiStack>
              </UiStack>
            </UiCard>
            </UiScrollReveal>

            <!-- Contact Methods; the whole card goes when the operator set none of its rows. -->
            <UiScrollReveal v-if="contactEmail || contactPhone || workingHours" :step="1">
            <UiCard tone="bare" class="rd-card" data-testid="contact-methods">
              <UiHeading :level="3" class="mb-4">
                {{ t('contact.info.contactMethods.title') }}
              </UiHeading>

              <UiStack gap="sm">
                <!-- Email -->
                <UiLink
                  v-if="contactEmail"
                  :href="`mailto:${contactEmail}`"
                  tone="inherit"
                  :underline="false"
                  class="group flex items-center gap-3 rounded-lg p-3 hover:bg-surface-row hover:[.tpl-classic_&]:bg-classic-surface-2"
                  testid="contact-email-link"
                >
                  <UiTile
                    :icon="Mail"
                    size="xl"
                    class="bg-primary-500/20 text-text-accent [.tpl-classic_&]:rounded-md [.tpl-classic_&]:border [.tpl-classic_&]:border-classic-border [.tpl-classic_&]:bg-classic-brand-soft [.tpl-classic_&]:text-classic-brand"
                  />
                  <UiStack gap="none">
                    <UiText :as="UiTextTag.Span" size="xs" tone="muted">
                      {{ t('contact.info.contactMethods.email') }}
                    </UiText>
                    <UiText
                      :as="UiTextTag.Span"
                      size="sm"
                      weight="semibold"
                      class="transition-colors group-hover:text-text-accent group-hover:[.tpl-classic_&]:text-classic-brand"
                    >
                      {{ contactEmail }}
                    </UiText>
                  </UiStack>
                </UiLink>

                <!-- Phone -->
                <UiLink
                  v-if="contactPhone"
                  :href="`tel:${contactPhoneLink}`"
                  tone="inherit"
                  :underline="false"
                  class="group flex items-center gap-3 rounded-lg p-3 hover:bg-surface-row hover:[.tpl-classic_&]:bg-classic-surface-2"
                  testid="contact-phone-link"
                >
                  <UiTile
                    :icon="Phone"
                    size="xl"
                    class="bg-secondary-500/20 text-accent-secondary [.tpl-classic_&]:rounded-md [.tpl-classic_&]:border [.tpl-classic_&]:border-classic-border [.tpl-classic_&]:bg-classic-brand-soft [.tpl-classic_&]:text-classic-brand"
                  />
                  <UiStack gap="none">
                    <UiText :as="UiTextTag.Span" size="xs" tone="muted">
                      {{ t('contact.info.contactMethods.phone') }}
                    </UiText>
                    <UiText
                      :as="UiTextTag.Span"
                      size="sm"
                      weight="semibold"
                      class="transition-colors group-hover:text-accent-secondary group-hover:[.tpl-classic_&]:text-classic-brand"
                    >
                      {{ contactPhone }}
                    </UiText>
                  </UiStack>
                </UiLink>

                <!-- Working Hours -->
                <UiStack
                  v-if="workingHours"
                  direction="row"
                  align="center"
                  gap="sm"
                  class="p-3"
                  data-testid="contact-hours"
                >
                  <UiTile
                    :icon="Clock"
                    size="xl"
                    class="bg-status-cyan/20 text-status-cyan [.tpl-classic_&]:rounded-md [.tpl-classic_&]:border [.tpl-classic_&]:border-classic-border [.tpl-classic_&]:bg-classic-brand-soft [.tpl-classic_&]:text-classic-brand"
                  />
                  <UiStack gap="none">
                    <UiText :as="UiTextTag.Span" size="xs" tone="muted">
                      {{ t('contact.info.contactMethods.workingHours') }}
                    </UiText>
                    <UiText :as="UiTextTag.Span" size="sm" weight="semibold">
                      {{ workingHours }}
                    </UiText>
                  </UiStack>
                </UiStack>
              </UiStack>
            </UiCard>
            </UiScrollReveal>

            <!-- The operator's own contact channels -->
            <UiScrollReveal v-if="channels.length" :step="2">
            <UiCard tone="bare" class="rd-card">
              <UiHeading :level="3" class="mb-4">
                {{ t('contact.info.quickConnect.title') }}
              </UiHeading>

              <UiGrid cols="2" gap="sm" class="grid-cols-2">
                <UiLink
                  v-for="(channel, index) in channels"
                  :key="`${index}-${channel.url}`"
                  :href="channel.url"
                  :external="channel.external"
                  tone="inherit"
                  :underline="false"
                  :title="channel.hint || undefined"
                  class="rd-chip group min-h-[52px] justify-center rounded-xl p-4 transition-transform hover:-translate-y-0.5"
                  :testid="`contact-channel-${index}`"
                >
                  <component
                    :is="CONTACT_CHANNEL_ICON_COMPONENTS[channel.icon]"
                    :size="24"
                    :stroke-width="2"
                    class="text-rd-accent"
                    aria-hidden="true"
                  />
                  <UiText :as="UiTextTag.Span" size="sm" weight="semibold">
                    {{ channel.label }}
                  </UiText>
                  <UiText v-if="channel.hint" :as="UiTextTag.Span" class="sr-only">
                    {{ channel.hint }}
                  </UiText>
                </UiLink>
              </UiGrid>
            </UiCard>
            </UiScrollReveal>

            <!-- Map widget -->
            <UiScrollReveal v-if="mapSrc" :step="3">
              <UiEmbed :src="mapSrc" :title="t('contact.map.title')" data-testid="contact-map" />
            </UiScrollReveal>
          </UiStack>
        </template>

        <!-- Left: Contact Form -->
        <template #end>
          <UiCard
            tone="bare"
            padding="xl"
            class="rd-card rd-gradient-border rd-rise relative overflow-hidden shadow-[var(--rd-shadow-3)]"
          >
            <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ t('rdHome.contact.formEyebrow') }}</UiText>
            <UiHeading :level="2" size="bare" class="mt-1 font-display text-2xl font-bold tracking-tight text-rd-text">
              {{ t('contact.form.title') }}
            </UiHeading>
            <UiText size="sm" tone="inherit" class="mb-6 mt-1 text-rd-muted">
              {{ t('rdHome.contact.formHint') }}
            </UiText>

            <UiForm spacing="lg" data-testid="contact-form" @submit="handleSubmit">
              <!-- Name -->
              <UiInput
                v-model="formData.name"
                data-testid="contact-name"
                :label="t('contact.form.name')"
                :placeholder="t('contact.form.placeholders.name')"
                :error="fieldErrors.name"
                icon="mdi:account"
                required
              />

              <!-- Email -->
              <UiInput
                v-model="formData.email"
                data-testid="contact-email"
                type="email"
                :label="t('contact.form.email')"
                :placeholder="t('contact.form.placeholders.email')"
                :error="fieldErrors.email"
                icon="mdi:email"
                required
              />

              <!-- Phone -->
              <UiInput
                v-model="formData.phone"
                data-testid="contact-phone"
                type="tel"
                :label="t('contact.form.phone')"
                :placeholder="t('contact.form.placeholders.phone')"
                :error="fieldErrors.phone"
                icon="mdi:phone"
              />

              <!-- Service Type -->
              <UiDropdown
                v-model="formData.serviceType"
                data-testid="contact-service"
                :label="t('contact.form.service')"
                :placeholder="t('contact.form.placeholders.service')"
                :options="serviceOptions"
                :error="fieldErrors.service"
                icon="mdi:format-list-bulleted"
                required
              />

              <!-- Message -->
              <UiTextarea
                v-model="formData.message"
                data-testid="contact-message"
                :label="t('contact.form.message')"
                :placeholder="t('contact.form.placeholders.message')"
                :error="fieldErrors.message"
                :rows="6"
                required
              />

              <!-- Consent -->
              <UiCheckbox
                v-model="formData.consent"
                data-testid="contact-consent"
                required
              >
                <UiText :as="UiTextTag.Span" size="sm" tone="muted">
                  {{ t('contact.form.consentPrefix') }}
                  <UiLink tone="primary" :to="localePath(SITE_PRIVACY_PATH)" :underline="false" testid="contact-privacy-link">
                    {{ t('contact.form.consentLink') }}
                  </UiLink>
                  {{ t('contact.form.consentSuffix') }}
                </UiText>
              </UiCheckbox>

              <!-- Submit Button -->
              <UiButton
                type="submit"
                :title="t('contact.form.submit')"
                :aria-label="t('contact.form.submit')"
                data-testid="contact-submit"
                variant="bare"
                size="lg"
                full-width
                :loading="contactLoading"
                class="rd-btn-brand rounded-xl font-semibold"
              >
                <Send v-if="!contactLoading" :size="18" :stroke-width="2" class="mr-2" />
                {{ t('common.send') }}
              </UiButton>

              <!-- Failure Message. Rendered from the API's answer, never from a sentence
                   written here: see handleSubmit. -->
              <Transition
                enter-active-class="transition duration-300 ease-out"
                leave-active-class="transition duration-300 ease-in"
                enter-from-class="opacity-0 -translate-y-2.5"
                leave-to-class="opacity-0 -translate-y-2.5"
              >
                <UiAlert v-if="errorMessage" variant="error" data-testid="contact-error">
                  {{ errorMessage }}
                </UiAlert>
              </Transition>

              <!-- Success Message -->
              <Transition
                enter-active-class="transition duration-300 ease-out"
                leave-active-class="transition duration-300 ease-in"
                enter-from-class="opacity-0 -translate-y-2.5"
                leave-to-class="opacity-0 -translate-y-2.5"
              >
                <UiAlert
                  v-if="showSuccess"
                  variant="success"
                  :title="t('contact.form.success.title')"
                  data-testid="contact-success"
                >
                  {{ t('contact.form.success.subtitle') }}
                </UiAlert>
              </Transition>
            </UiForm>
          </UiCard>
        </template>
      </UiSplit>
    </UiSection>

    <!-- FAQ Preview -->
    <SectionsFAQ :limit="4" :show-categories="false" />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Contact page with form and contact information, on the redesign's surfaces: a hero with drifting brand glows, the
 * form on a gradient-edged card with the brand send button, and the operator's channels on cards that rise into place
 * one after another. With no channel published the column says so instead of standing empty.
 */

import { Send, Building2, Mail, Phone, Clock } from 'lucide-vue-next'
import MarketingPageHero from '~/components/marketing/MarketingPageHero.vue'
import { CONTACT_CHANNEL_ICON_COMPONENTS } from '~/utils/contactChannelIcon'
import { ColorMode } from '~/types/colormode'
import { APP_LOCALES } from '~/constants/appLocales'
import { SCHEMA_ORG_CONTEXT } from '~/constants/schemaOrg'
import { SUCCESS_BANNER_MS } from '~/constants/uiDefaults'
import { useSupportStore } from '~/stores/support'
import { ContactService } from '~/types/contactservice'
import { SubmitOutcome } from '~/types/submitoutcome'
import { SeoPageType } from '~/types/seopagetype'
import { SITE_CONTACT_PATH, SITE_PRIVACY_PATH } from '~/constants/siteRoutes'
import { UiTextTag } from '~/utils/ui/enums'

/** Operator-set working hours with their time zone; empty when unset. */
const { workingHours } = useContactHours()

/** Translates a key in the active language. */
const { t } = useI18n()

/** Operator-set site name that the SEO copy interpolates as `{site}`. */
const { name: siteName } = useSiteIdentity()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()

// SEO setup with canonical, hreflang, OG, Twitter tags
/** Sets the canonical, hreflang and social tags of the page; `baseUrl` is the site origin. */
const { baseUrl } = useSeo({
  title: t('seo.contact.title', { site: siteName.value }),
  description: t('seo.contact.description', { site: siteName.value }),
  keywords: t('seo.contact.keywords', { site: siteName.value }),
  type: SeoPageType.Website,
  path: SITE_CONTACT_PATH
})

// Schema.org
/** Builders and the publisher of the schema.org structured data. */
const { organizationSchema, injectSchema } = useSchemaOrg()
injectSchema([
  organizationSchema(),
  {
    '@context': SCHEMA_ORG_CONTEXT,
    '@type': 'ContactPage',
    '@id': `${baseUrl}/contact#contactpage`,
    url: `${baseUrl}/contact`,
    name: t('seo.contact.title'),
    description: t('seo.contact.description', { site: siteName.value }),
    inLanguage: [...APP_LOCALES],
    mainEntity: { '@id': `${baseUrl}/#organization` }
  }
])

/** The operator's contact details; each row is hidden when its setting is empty. */
const {
  email: contactEmail,
  phone: contactPhone,
  phoneLink: contactPhoneLink,
  channels,
  address,
  mapUrl,
} = useContactDetails()

/** Whether the page is in dark mode; flips when the visitor toggles the colour mode. */
const { isDark } = useAppColorMode()

/** The operator's map address with the theme that follows the colour mode; empty hides the map. */
const mapSrc = computed(() => {
  if (!mapUrl.value) {
    return ''
  }
  const url = new URL(mapUrl.value)
  url.searchParams.set('theme', isDark.value ? ColorMode.Dark : ColorMode.Light)
  return url.toString()
})

/** What the visitor typed into the contact form. */
interface ContactFormState {
  /** Full name. */
  name: string
  /** Reply address. */
  email: string
  /** Optional phone number. */
  phone: string
  /** The service the enquiry is about (a {@link ContactService} value); empty until one is picked. */
  serviceType: string
  /** The message body. */
  message: string
  /** Whether the privacy policy box is ticked. */
  consent: boolean
}

/**
 * Builds an empty form.
 *
 * @returns A form with every field blank and the consent box unticked.
 */
const emptyForm = (): ContactFormState => ({
  name: '',
  email: '',
  phone: '',
  serviceType: '',
  message: '',
  consent: false
})

/** The form's current values. */
const formData = ref<ContactFormState>(emptyForm())

/** Locale key that labels each service. */
const SERVICE_LABEL_KEYS: Record<ContactService, string> = {
  [ContactService.Hosting]: 'contact.form.serviceOptions.hosting',
  [ContactService.Domains]: 'contact.form.serviceOptions.domains',
  [ContactService.Servers]: 'contact.form.serviceOptions.servers',
  [ContactService.Billing]: 'contact.form.serviceOptions.billing',
  [ContactService.Support]: 'contact.form.serviceOptions.support',
  [ContactService.Other]: 'contact.form.serviceOptions.other'
}

/** The dropdown's choices, labelled in the active language. */
const serviceOptions = computed(() => Object.values(ContactService).map(service => ({
  value: service,
  label: t(SERVICE_LABEL_KEYS[service])
})))

/** Submission state of the contact form; the store owns the loading flag, the refusal and its field messages. */
const { contactLoading, contactError, fieldErrors } = storeToRefs(useSupportStore())
/** Sends the contact form through the support store. */
const { sendContactMessage } = useSupportStore()

/** True for a few seconds after the message was accepted. */
const showSuccess = ref(false)

/** A client-side refusal (missing consent); the API's own refusal lives in the store. */
const localError = ref('')

/** The failure currently shown under the form, or `''` when the last attempt did not fail. */
const errorMessage = computed(() => localError.value || contactError.value)

/**
 * Submits the contact form.
 *
 * The success state is set **only** after the POST resolves. The route behind it answers 204
 * once the backend's SMTP relay has accepted the message and rejects otherwise, so the visitor
 * is never told a message was sent that was not.
 *
 * Failure wording comes from the response, whole. The API resolves it from its own resources
 * in the language `X-Language` asked for, so CONTACT_SEND_FAILED and CONTACT_NOT_CONFIGURED
 * arrive in ru or hy like every other refusal.
 * The recovery action still differs between them, and that difference is carried by the wording
 * the API chose: the unconfigured-inbox sentence sends the visitor to the phone number and email
 * beside the form rather than inviting a retry. No sentence is written here.
 */
const handleSubmit = async (): Promise<void> => {
  localError.value = ''

  // A guard before any request is possible, which `api-driven-frontend.md` allows as one of its
  // two exceptions. The consent box is not part of the endpoint's contract, so there is no
  // server-side rule whose wording this could borrow.
  if (!formData.value.consent) {
    localError.value = t('contact.form.error.consentRequired')
    return
  }

  const outcome = await sendContactMessage({
    name: formData.value.name,
    email: formData.value.email,
    phone: formData.value.phone,
    service: formData.value.serviceType,
    message: formData.value.message,
    timestamp: new Date().toLocaleString()
  })

  if (outcome === SubmitOutcome.Sent) {
    showSuccess.value = true
    formData.value = emptyForm()

    // Hide the success message once the banner time has passed
    setTimeout(() => {
      showSuccess.value = false
    }, SUCCESS_BANNER_MS)
  }
}
</script>
