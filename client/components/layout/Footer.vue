<template>
  <UiStack
    :as="UiStackTag.Footer"
    gap="none"
    class="relative isolate overflow-hidden border-t border-rd-line bg-rd-surface"
    data-testid="layout-footer"
  >
    <!-- A brand-gradient hairline along the top edge and a soft glow behind the call to action. -->
    <UiDecor class="inset-x-0 top-0 h-px bg-[image:var(--rd-grad)] opacity-70" />
    <MarketingGlow :grid="false" class="opacity-60" />

    <!-- Top band: one line of copy and the two ways in, on a frosted panel. -->
    <UiStack gap="none" data-testid="footer-cta">
      <UiContainer class="w-full pt-10 sm:pt-12">
        <UiStack gap="md" align="start" class="rd-glass-card rounded-2xl p-4 shadow-[var(--rd-shadow-2)] md:flex-row md:items-center md:justify-between sm:p-6 md:p-8">
          <UiStack gap="xs" class="min-w-0">
            <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ $t('rdHome.footer.eyebrow') }}</UiText>
            <UiHeading :level="UiHeadingLevel.H2" size="bare" class="font-display text-lg font-bold sm:text-2xl tracking-tight text-rd-text">
              {{ $t('footer.cta.title') }}
            </UiHeading>
            <UiText tone="inherit" size="sm" class="text-rd-muted">
              {{ $t('footer.cta.text') }}
            </UiText>
          </UiStack>
          <UiStack direction="row" align="center" gap="sm" class="w-full max-sm:flex-col max-sm:items-stretch md:w-auto">
            <SectionsDomainSearch size="md" class="min-w-0 flex-1 sm:min-w-[24rem] md:w-[28rem] md:flex-none" />
            <UiButton :to="localePath(SITE_PRODUCTS_PATH)" :variant="UiButtonVariant.Bare" size="md" class="rd-btn-brand shrink-0 whitespace-nowrap rounded-xl px-4 font-semibold sm:px-5 max-sm:w-full" data-testid="footer-cta-plans">
              {{ $t('common.getStarted') }}
            </UiButton>
          </UiStack>
        </UiStack>
      </UiContainer>
    </UiStack>

    <UiContainer class="w-full py-10 sm:py-12">
      <UiGrid cols="1" gap="none" class="gap-x-4 gap-y-8 max-sm:grid-cols-2 sm:grid-cols-3 sm:gap-10 lg:grid-cols-7">
        <!-- Brand block -->
        <UiStack gap="none" class="col-span-2 min-w-0 sm:col-span-3 lg:col-span-2" data-testid="footer-brand">
          <UiStack direction="row" align="center" gap="sm" class="text-rd-text">
            <!-- Logo image cap: intrinsically small UI, not page layout. -->
            <LogoLockup img-class="h-9 w-auto max-w-[180px] object-contain" mark-class="h-9 w-9" name-class="text-lg font-bold" />
          </UiStack>
          <UiText tone="inherit" size="sm" class="mt-4 max-w-[75ch] leading-relaxed text-rd-muted">
            {{ $t('footer.tagline') }}
          </UiText>

          <UiStack gap="none" class="mt-3 sm:mt-5 sm:gap-2">
            <UiFooterLink v-if="contactEmail" :href="`mailto:${contactEmail}`" :variant="UiFooterLinkVariant.Classic" class="text-sm" testid="footer-email">
              {{ contactEmail }}
            </UiFooterLink>
            <UiFooterLink v-if="contactPhone" :href="`tel:${contactPhoneLink}`" :variant="UiFooterLinkVariant.Classic" class="text-sm" testid="footer-phone">
              {{ contactPhone }}
            </UiFooterLink>
            <UiText v-if="contactAddress" tone="inherit" size="sm" class="text-rd-muted" data-testid="footer-address">
              {{ contactAddress }}
            </UiText>
          </UiStack>

          <!-- Generic trust marks only: icons and plain words, no third party logos. -->
          <UiList list-style="plain" class="mt-4 flex flex-wrap gap-2 sm:mt-6" data-testid="footer-trust">
            <UiListItem v-for="mark in trustMarks" :key="mark.key">
              <UiStack direction="row" align="center" gap="xs" class="rd-chip min-h-[30px] px-3 text-rd-muted">
                <component :is="mark.icon" :size="14" class="shrink-0 text-rd-accent" aria-hidden="true" />
                <UiText :as="UiTextTag.Span" tone="inherit" size="xs">{{ mark.label }}</UiText>
              </UiStack>
            </UiListItem>
          </UiList>
        </UiStack>

        <LayoutFooterColumn
          v-for="column in columns"
          :key="column.key"
          :column="column.key"
          :title="column.title"
          :links="column.links"
        />
      </UiGrid>
    </UiContainer>

    <!-- Bottom row: copyright on the left, pickers and theme on the right. -->
    <UiStack gap="none" class="border-t border-rd-line" data-testid="footer-bottom">
      <UiContainer class="w-full py-6 max-sm:pb-24 sm:py-5">
        <UiStack gap="none" align="start" class="gap-3 sm:flex-row sm:items-center sm:justify-between sm:gap-4">
          <UiStack direction="row" wrap align="center" gap="none" class="gap-x-4 gap-y-2">
            <UiText tone="inherit" size="sm" class="text-rd-faint">
              © {{ currentYear }} {{ BRAND_NAME }}. {{ $t('footer.bottom.rights') }}
            </UiText>
            <!-- A live link to the status page: the breathing dot says the site is up. -->
            <UiLink
              :to="localePath(SITE_STATUS_PATH)"
              tone="inherit"
              :underline="false"
              class="rd-chip min-h-11 px-3 text-xs sm:min-h-[30px]"
              testid="footer-status"
            >
              <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-live-dot text-rd-ok" aria-hidden="true" />
              {{ $t('rdHome.footer.status') }}
            </UiLink>
          </UiStack>
          <UiStack direction="row" wrap align="center" gap="sm">
            <UiLanguageSwitcher />
            <UiCurrencySwitcher :placement="UiPlacement.Top" :align="UiMenuAlign.Start" />
            <UiThemeToggle />
          </UiStack>
        </UiStack>
      </UiContainer>
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * LayoutFooter. The classic storefront footer on the redesign's surface: a brand-gradient hairline on top, a soft
 * brand glow, the call to action on a frosted panel, a brand block with the
 * operator's contact details, five link columns (hosting plan groups from the catalogue, domains,
 * company, support, legal) and a bottom row with the copyright, language and currency pickers and
 * the theme toggle, beside a live link to the status page. It sits on the redesign's card surface with a visible top
 * border so it reads as its own block in both colour modes.
 */
import { CreditCard, Lock, ShieldCheck } from 'lucide-vue-next'
import type { Component } from 'vue'
import LogoLockup from '~/components/LogoLockup.vue'
import LayoutFooterColumn from '~/components/layout/FooterColumn.vue'
import MarketingGlow from '~/components/marketing/MarketingGlow.vue'
import {
  SITE_ACCEPTABLE_USE_PATH,
  SITE_ABOUT_PATH,
  SITE_ANNOUNCEMENTS_PATH,
  SITE_CONTACT_PATH,
  SITE_COOKIE_POLICY_PATH,
  SITE_DOMAINS_PATH,
  SITE_DOMAINS_TRANSFER_PATH,
  SITE_FAQ_PATH,
  SITE_KNOWLEDGEBASE_PATH,
  SITE_PRIVACY_PATH,
  SITE_PRODUCTS_PATH,
  SITE_REFUND_POLICY_PATH,
  SITE_STATUS_PATH,
  SITE_TERMS_PATH,
  siteProductFamilyPath,
} from '~/constants/siteRoutes'
import { useAboutText } from '~/composables/useAboutText'
import { useCatalogStore } from '~/stores/catalog'
import type { FooterLink } from '~/types/footerlink'
import { familyKey } from '~/utils/catalogGroups'
import { UiButtonVariant, UiFooterLinkVariant, UiHeadingLevel, UiMenuAlign, UiPlacement, UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** One trust mark: a generic icon and its label. */
interface TrustMark {
  /** Stable key. */
  key: string
  /** Generic icon component. */
  icon: Component
  /** Translated label. */
  label: string
}

/** One link column of the footer. */
interface FooterColumn {
  /** Stable key, used in test ids. */
  key: string
  /** Translated heading. */
  title: string
  /** The column's links. */
  links: FooterLink[]
}

/** Translate function. */
const { t } = useI18n()

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

/** Company name shown in the copyright line: the operator's site name. */
const { name: BRAND_NAME } = useSiteIdentity()

/** Operator contact channels: email, phone as typed, phone for a `tel:` link, and address. */
const { email: contactEmail, phone: contactPhone, phoneLink: contactPhoneLink, address: contactAddress } = useContactDetails()

/** The operator's About story; an install that sets none has no About page, so no link to it either. */
const { paragraphs: aboutParagraphs } = useAboutText()

/** The public catalogue, source of the hosting plan groups. */
const catalog = useCatalogStore()

/** Generic payment and trust marks; icons only, never a third party logo. */
const trustMarks = computed<TrustMark[]>(() => [
  { key: 'secure', icon: Lock, label: t('footer.trust.secure') },
  { key: 'payments', icon: CreditCard, label: t('footer.trust.payments') },
  { key: 'guarantee', icon: ShieldCheck, label: t('footer.trust.guarantee') },
])

/** Hosting column: the all-plans entry, then every plan group the storefront shows. */
const hostingLinks = computed<FooterLink[]>(() => [
  { key: 'all', label: t('footer.hosting.all'), to: localePath(SITE_PRODUCTS_PATH) },
  ...catalog.familyGroups.map((group) => ({
    key: `group-${group.id}`,
    label: group.name,
    to: localePath(siteProductFamilyPath(familyKey(group))),
  })),
])

/** The link columns, in display order. */
const columns = computed<FooterColumn[]>(() => [
  { key: 'hosting', title: t('footer.columns.hosting'), links: hostingLinks.value },
  {
    key: 'domains',
    title: t('footer.columns.domains'),
    links: [
      { key: 'register', label: t('footer.domains.register'), to: localePath(SITE_DOMAINS_PATH) },
      { key: 'transfer', label: t('footer.domains.transfer'), to: localePath(SITE_DOMAINS_TRANSFER_PATH) },
      { key: 'pricing', label: t('footer.domains.pricing'), to: localePath(SITE_DOMAINS_PATH) },
    ],
  },
  {
    key: 'company',
    title: t('footer.columns.company'),
    links: [
      // The About page forwards to contact when no story is set: a link labelled "About us" there would lie.
      ...(aboutParagraphs.value.length > 0 ? [{ key: 'about', label: t('footer.company.about'), to: localePath(SITE_ABOUT_PATH) }] : []),
      { key: 'contact', label: t('footer.company.contact'), to: localePath(SITE_CONTACT_PATH) },
      { key: 'announcements', label: t('footer.company.announcements'), to: localePath(SITE_ANNOUNCEMENTS_PATH) },
    ],
  },
  {
    key: 'support',
    title: t('footer.columns.support'),
    links: [
      { key: 'help', label: t('footer.support.help'), to: localePath(SITE_KNOWLEDGEBASE_PATH) },
      { key: 'faq', label: t('footer.support.faq'), to: localePath(SITE_FAQ_PATH) },
      { key: 'status', label: t('status.title'), to: localePath(SITE_STATUS_PATH) },
      { key: 'ticket', label: t('footer.support.ticket'), to: localePath(SITE_CONTACT_PATH) },
    ],
  },
  {
    key: 'legal',
    title: t('footer.columns.legal'),
    links: [
      { key: 'privacy', label: t('footer.bottom.privacy'), to: localePath(SITE_PRIVACY_PATH) },
      { key: 'cookies', label: t('footer.bottom.cookies'), to: localePath(SITE_COOKIE_POLICY_PATH) },
      { key: 'terms', label: t('footer.bottom.terms'), to: localePath(SITE_TERMS_PATH) },
      { key: 'refund', label: t('footer.bottom.refund'), to: localePath(SITE_REFUND_POLICY_PATH) },
      { key: 'acceptableUse', label: t('footer.bottom.acceptableUse'), to: localePath(SITE_ACCEPTABLE_USE_PATH) },
    ],
  },
])

/** Current year for the copyright line. */
const currentYear = new Date().getFullYear()

/** Reads the plan groups once in the browser when no page has loaded them yet. */
onMounted(async () => {
  if (catalog.productGroups.length === 0) {
    await catalog.loadProductGroups()
  }
})
</script>
