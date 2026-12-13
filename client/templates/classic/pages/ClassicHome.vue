<template>
  <UiStack gap="none" class="rd-page" data-testid="classic-home">
    <!-- H1 for SEO: visually hidden, semantically the first heading on the page -->
    <UiHeading :level="UiHeadingLevel.H1" class="sr-only" data-testid="classic-home-title">{{ $t('seo.home.h1') }}</UiHeading>

    <!-- Hero: products full-screen slider (not toggleable) -->
    <SectionsProductsFullSlider />

    <!-- Performance figures -->
    <SectionsPerformance v-if="isVisible(HomeSection.Performance)" />

    <!-- The rest of the page rises into place section by section as it scrolls into view. -->
    <!-- Plans / products -->
    <UiScrollReveal v-if="isVisible(HomeSection.Plans)">
      <SectionsProducts />
    </UiScrollReveal>

    <!-- Why choose us / services -->
    <UiScrollReveal v-if="isVisible(HomeSection.Services)">
      <SectionsWhyChooseUs />
    </UiScrollReveal>

    <!-- Server locations -->
    <UiScrollReveal v-if="isVisible(HomeSection.Locations)">
      <SectionsLocations />
    </UiScrollReveal>

    <!-- Security -->
    <UiScrollReveal v-if="isVisible(HomeSection.Security)">
      <SectionsSecurity />
    </UiScrollReveal>

    <!-- One-click apps -->
    <UiScrollReveal v-if="isVisible(HomeSection.Apps)">
      <SectionsApps />
    </UiScrollReveal>

    <!-- Guarantees -->
    <UiScrollReveal v-if="isVisible(HomeSection.Guarantees)">
      <SectionsGuarantees />
    </UiScrollReveal>

    <!-- Process -->
    <UiScrollReveal v-if="isVisible(HomeSection.Process)">
      <SectionsProcess />
    </UiScrollReveal>

    <!-- Testimonials -->
    <UiScrollReveal v-if="isVisible(HomeSection.Testimonials)">
      <SectionsTestimonials />
    </UiScrollReveal>

    <!-- Support channels -->
    <UiScrollReveal v-if="isVisible(HomeSection.Support)">
      <SectionsSupport />
    </UiScrollReveal>

    <!-- Partners / clients logos: one section for both the Partners and the Trusted by switches -->
    <UiScrollReveal v-if="isPartnersVisible(isVisible)">
      <SectionsPartners />
    </UiScrollReveal>

    <!-- FAQ -->
    <UiScrollReveal v-if="isVisible(HomeSection.Faq)">
      <SectionsFAQ :limit="HOME_FAQ_LIMIT" :show-categories="false" />
    </UiScrollReveal>

    <!-- Call to action: reveals itself -->
    <SectionsCTA v-if="isVisible(HomeSection.Cta)" />
  </UiStack>
</template>

<script setup lang="ts">
/**
 * ClassicHome. The classic template's homepage on the redesigned page ground (`rd-page`, two soft brand glows): a
 * hidden H1 followed by the marketing sections in hosting-site order, each rising into place the first time it scrolls
 * into view (the server markup shows them as is). Every section except the hero is switched on or off by its
 * `portal.sections.*` setting through {@link useHomeSections}; the classic template has no projects section, so that
 * toggle has nothing to hide here.
 */
import { HOME_FAQ_LIMIT } from '~/constants/faq'
import { HomeSection } from '~/constants/homeSection'
import { isPartnersVisible } from '~/utils/partnersVisible'
import { UiHeadingLevel } from '~/utils/ui/enums'
import UiScrollReveal from '~/components/ui/UiScrollReveal.vue'

/** Whether a home section is switched on. */
const { isVisible } = useHomeSections()
</script>
