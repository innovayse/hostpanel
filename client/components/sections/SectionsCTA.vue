<template>
  <UiSection :contained="false" padding="lg" data-testid="sections-cta">
    <UiContainer>
      <!-- Enters with the CSS reveal, so the server markup is never hidden; still for a reader who asked for less motion. -->
      <UiStack align="center" gap="none" class="rd-promo animate-reveal-up motion-reduce:animate-none px-4 py-10 text-center sm:px-6 sm:py-14 md:px-12 md:py-20">
          <UiDecor class="rd-float -right-10 -top-10 h-48 w-48 rounded-full rd-glow-light" />
          <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow mb-4 text-on-brand/70">{{ $t('rdHome.footer.eyebrow') }}</UiText>
          <UiHeading :level="2" size="bare" class="mb-4 max-w-[75ch] font-display text-xl font-bold tracking-tight text-on-brand break-words sm:text-3xl md:text-5xl">{{ $t('cta.title') }}</UiHeading>

          <UiText size="lg" tone="inherit" class="mx-auto mb-9 max-w-[75ch] text-on-brand/80">{{ $t('cta.subtitle') }}</UiText>

          <UiStack align="center" justify="center" gap="sm" class="sm:flex-row">
            <UiButton :to="localePath(SITE_HOSTING_PATH)" variant="bare" size="lg" class="group rounded-xl bg-on-brand px-7 font-semibold text-rd-promo-bg shadow-[var(--rd-shadow-3)] transition-transform hover:-translate-y-0.5" data-testid="cta-plans">
              {{ $t('cta.button') }}
              <ArrowRight :size="18" :stroke-width="2" class="ml-2 transition-transform duration-200 group-hover:translate-x-1" />
            </UiButton>
            <UiButton :to="localePath(SITE_CONTACT_PATH)" variant="bare" size="lg" class="rounded-xl border border-on-brand/30 px-7 font-semibold text-on-brand hover:bg-on-brand/10" data-testid="cta-contact">
              {{ $t('common.contactUs') }}
            </UiButton>
          </UiStack>
      </UiStack>
    </UiContainer>
  </UiSection>
</template>

<script setup lang="ts">
/**
 * Call-to-action band that closes a marketing page: the deep brand promo panel (two coloured glows on a dark ground,
 * white text in both modes) with a hosting headline, "See hosting plans" as the main action and a "Talk to us" contact
 * link (the footer band already carries the domain search). It rises into place the first time it is seen; the server
 * markup shows it as is.
 */
import { ArrowRight } from 'lucide-vue-next'
import { SITE_CONTACT_PATH, SITE_HOSTING_PATH } from '~/constants/siteRoutes'
import { UiTextTag } from '~/utils/ui/enums'

/** Prefixes a path with the active language. */
const localePath = useLocalePath()
</script>
