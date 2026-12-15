<template>
  <UiStack gap="none" class="rd-page overflow-x-hidden pb-16" data-testid="classic-hosting">
    <!-- Hero: drifting brand glow, gradient headline, the cycle switch and the trust chips -->
    <CatalogRdHero
      :eyebrow="$t('rdCatalog.hosting.eyebrow')"
      :title="$t('rdCatalog.hosting.title')"
      :accent="$t('rdCatalog.hosting.titleAccent')"
      :subtitle="$t('rdCatalog.hosting.subtitle')"
      testid="classic-hosting-hero"
    >
      <UiStack v-if="!pending && !error && cycleOptions.length > 1" direction="row" align="center" gap="sm" wrap>
        <UiSegmentedControl
          v-model="selectedCycle"
          :options="cycleOptions"
          :label="t('hosting.billingCycles')"
          size="sm"
          testid="classic-hosting-cycles"
          class="max-w-full overflow-x-auto no-scrollbar"
        />
        <Transition enter-active-class="rd-pop" mode="out-in">
          <UiBlock v-if="bestSaving > 0" :key="selectedCycle" as="span" class="rd-chip !border-rd-ok !text-rd-ok" data-testid="classic-hosting-saving">
            <Sparkles :size="14" :stroke-width="2" />
            {{ $t('rdCatalog.hosting.save', { pct: bestSaving }) }}
          </UiBlock>
        </Transition>
      </UiStack>
      <!-- Kept for the page title test id the e2e suite reads. -->
      <UiBlock as="span" class="sr-only" data-testid="classic-hosting-title">{{ $t('hosting.title') }} {{ $t('hosting.titleHighlight') }}</UiBlock>
    </CatalogRdHero>

    <!-- Plans -->
    <UiSection :contained="false" padding="md" class="relative pt-10 md:pt-14">
      <UiContainer>
        <!-- Loading: three plan cards in the shape they will take -->
        <UiGrid v-if="pending" cols="3" gap="lg" class="py-4" data-testid="classic-hosting-loading">
          <UiCard v-for="i in 3" :key="i" tone="bare" padding="lg" class="rd-card flex h-[440px] flex-col gap-4">
            <UiBlock as="span" class="rd-shimmer block h-6 w-1/2" />
            <UiBlock as="span" class="rd-shimmer block h-4 w-3/4" />
            <UiBlock as="span" class="rd-shimmer block h-14 w-2/3" />
            <UiBlock v-for="j in 4" :key="j" as="span" class="rd-shimmer block h-3.5 w-full" />
            <UiBlock as="span" class="rd-shimmer mt-auto block h-11 w-full" />
          </UiCard>
        </UiGrid>

        <!-- Error -->
        <UiCard v-else-if="error" tone="bare" padding="xl" class="rd-card rd-rise mx-auto max-w-lg text-center" data-testid="classic-hosting-error">
          <UiStack align="center" gap="sm">
            <UiBlock as="span" class="grid h-14 w-14 place-items-center rounded-full bg-rd-bad/10 text-rd-bad">
              <AlertCircle :size="28" :stroke-width="2" />
            </UiBlock>
            <UiText tone="inherit" class="text-rd-muted">{{ $t('hosting.loadError') }}</UiText>
            <UiButton variant="primary" size="sm" class="mt-2" data-testid="classic-hosting-retry" @click="refresh()">{{ $t('common.retry') }}</UiButton>
          </UiStack>
        </UiCard>

        <!-- Nothing on sale -->
        <UiCard v-else-if="!catalogPlans.length" tone="bare" padding="none" class="rd-card rd-rise mx-auto max-w-lg border-dashed py-8" data-testid="classic-hosting-empty">
          <UiEmptyState :icon="Server" :title="$t('rdCatalog.hosting.emptyTitle')" :description="$t('rdCatalog.hosting.emptyBody')" />
        </UiCard>

        <template v-else>

          <!-- Free hosting -->
          <UiScrollReveal v-if="freePlan" class="mb-8 sm:mb-12" data-testid="classic-hosting-free">
            <UiCard tone="bare" padding="none" class="rd-card rd-gradient-border rd-lift p-4 sm:p-6 md:p-8">
              <UiStack align="center" justify="between" gap="xl" class="lg:flex-row">
                <UiStack gap="none" class="flex-1 text-center lg:text-left">
                  <UiStack direction="row" align="center" gap="xs" class="inline-flex self-center lg:self-start px-2.5 py-1 rounded-lg bg-rd-accent-soft mb-4">
                    <CheckCircle :size="14" class="text-rd-accent" />
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="uppercase tracking-wider text-rd-accent">{{ $t('hosting.getStartedForFree') }}</UiText>
                  </UiStack>
                  <UiHeading :level="UiHeadingLevel.H2" size="title" class="mb-3 text-2xl font-semibold text-rd-text md:text-3xl">
                    {{ formatPlanName(freePlan.name) }}
                  </UiHeading>
                  <!-- Interpolated, never `v-html`: the raw field is unsanitised operator HTML. -->
                  <UiText v-if="planSummary(freePlan)" tone="inherit" class="mb-5 max-w-[75ch] mx-auto lg:mx-0 leading-relaxed text-rd-muted">
                    {{ planSummary(freePlan) }}
                  </UiText>
                  <UiStack direction="row" wrap justify="center" gap="sm" class="lg:justify-start">
                    <UiStack
                      v-for="feature in planFeatures(freePlan).slice(0, 4)"
                      :key="feature"
                      direction="row"
                      align="center"
                      gap="xs"
                      class="text-xs md:text-sm text-rd-text bg-rd-surface-2 px-3 py-2 rounded-lg border border-rd-line"
                    >
                      <Check :size="14" class="text-rd-accent" />
                      {{ feature }}
                    </UiStack>
                  </UiStack>
                </UiStack>
                <UiStack align="center" gap="md" class="w-full lg:w-[280px] lg:items-end text-center lg:text-right">
                  <UiStack gap="none">
                    <UiText size="inherit" :as="UiTextTag.Span" tone="inherit" weight="bold" class="block text-xl text-rd-text sm:text-4xl">{{ $t('hosting.free') }}</UiText>
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="medium" class="uppercase tracking-wider text-rd-muted">{{ $t('hosting.foreverFree') }}</UiText>
                  </UiStack>
                  <UiStack gap="sm" class="w-full">
                    <UiButton variant="primary" size="lg" full-width data-testid="classic-hosting-free-add" @click="addToCart(freePlan)">
                      <ShoppingCart :size="18" class="mr-2" />
                      {{ cart.hasItem(freePlan.id, selectedCycle) ? $t('hosting.inCart') : $t('hosting.getStarted') }}
                    </UiButton>
                    <UiLink data-testid="classic-hosting-free-plan" :to="localePath(siteHostingPlanPath(planSlug(freePlan)))" tone="inherit" :underline="false" class="flex items-center justify-center gap-2 text-sm font-medium text-rd-accent hover:text-rd-accent group">
                      {{ $t('hosting.viewAllFeatures') }}
                      <ArrowRight :size="14" class="group-hover:translate-x-0.5 transition-transform" />
                    </UiLink>
                  </UiStack>
                </UiStack>
              </UiStack>
            </UiCard>

            <!-- Separator -->
            <UiStack align="center" gap="none" class="text-center mt-8 sm:mt-12 mb-2">
              <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="rd-eyebrow block">{{ $t('hosting.premiumSolutions') }}</UiText>
            </UiStack>
          </UiScrollReveal>

          <!-- Other plans grid -->
          <UiBalancedGrid :count="otherPlans.length" class="mb-8 pt-4" data-testid="classic-hosting-plans">
            <UiScrollReveal
              v-for="(plan, index) in otherPlans"
              :key="plan.id"
              :step="index"
              class="relative"
              data-testid="classic-hosting-plan"
            >
              <!-- Outside the card: the card clips its overflow, which hid a badge sitting on its edge. -->
              <UiStack v-if="isFeatured(plan)" gap="none" class="absolute -top-3.5 left-1/2 z-20 -translate-x-1/2" data-testid="classic-hosting-recommended">
                <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="rd-btn-brand inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-3.5 py-1.5 uppercase tracking-wider">
                  <Sparkles :size="12" :stroke-width="2.5" />
                  {{ $t('hosting.recommended') }}
                </UiText>
              </UiStack>
              <UiCard
                tone="bare"
                padding="none"
                class="rd-card rd-lift rd-spot group relative flex h-full flex-col overflow-hidden p-4 sm:p-6 sm:p-7"
                :class="isFeatured(plan) ? 'rd-gradient-border shadow-[var(--rd-glow)] lg:-translate-y-2 lg:hover:-translate-y-3' : ''"
                @pointermove="trackSpot"
              >
                <UiBlock v-if="isFeatured(plan)" as="span" class="pointer-events-none absolute inset-x-0 top-0 h-28 bg-[image:var(--rd-grad-soft)]" aria-hidden="true" />
                <UiStack gap="none" class="relative mb-5">
                  <UiBlock as="span" class="mb-3 grid h-11 w-11 place-items-center rounded-xl bg-rd-accent-soft text-rd-accent transition-transform duration-300 group-hover:scale-110 group-hover:-rotate-6">
                    <Server :size="20" :stroke-width="2" />
                  </UiBlock>
                  <UiLink data-testid="classic-hosting-plan-link" :to="localePath(siteHostingPlanPath(planSlug(plan)))" tone="inherit" :underline="false" class="mb-2 flex min-h-11 items-center sm:min-h-0">
                    <UiHeading :level="UiHeadingLevel.H2" size="title" class="font-display !text-xl !font-bold tracking-tight !text-rd-text transition-colors group-hover:!text-rd-accent md:!text-2xl">
                      {{ formatPlanName(plan.name) }}
                    </UiHeading>
                  </UiLink>
                  <!--
                    No tagline line: `ProductDto` has no such field, so it never rendered.
                    The summary below is parsed out of `description` and interpolated, never
                    `v-html` - the raw field is unsanitised operator HTML.
                  -->
                  <UiText v-if="planSummary(plan)" size="sm" tone="inherit" class="leading-relaxed line-clamp-2 min-h-[40px] text-rd-muted">
                    {{ planSummary(plan) }}
                  </UiText>
                </UiStack>

                <UiStack gap="none" class="relative mb-5 border-y border-rd-line py-4">
                  <UiStack v-if="planPrice(plan, selectedCycle) !== null" gap="none" class="mb-3">
                    <UiStack direction="row" align="start" gap="none" class="gap-1 items-baseline">
                      <UiText v-if="activeCurrencyPrefix" :as="UiTextTag.Span" size="inherit" tone="inherit" weight="semibold" class="text-lg text-rd-muted">{{ activeCurrencyPrefix }}</UiText>
                      <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" weight="bold" class="font-display text-[44px] leading-none tracking-tight text-rd-text" :class="{ 'rd-grad-text': isFeatured(plan) }" data-testid="classic-hosting-price">
                        <UiCountUp :value="planPrice(plan, selectedCycle) ?? 0" :format="formatAmount" :duration="650" />
                      </UiText>
                      <UiText v-if="activeCurrencySuffix" :as="UiTextTag.Span" size="inherit" tone="inherit" weight="semibold" class="text-lg ml-1 text-rd-muted">{{ activeCurrencySuffix }}</UiText>
                      <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="medium" class="ml-1 uppercase tracking-wider text-rd-faint">/ {{ cycleLabel(selectedCycle) }}</UiText>
                    </UiStack>
                    <Transition enter-active-class="rd-pop" mode="out-in">
                      <UiStack :key="selectedCycle" direction="row" align="center" gap="xs" wrap class="mt-2 min-h-[22px]">
                        <UiText v-if="monthlyEquivalent(plan)" :as="UiTextTag.Span" size="xs" tone="inherit" class="text-rd-muted">{{ $t('rdCatalog.hosting.perMonth', { price: monthlyEquivalent(plan) }) }}</UiText>
                        <UiText v-if="planSaving(plan) > 0" :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="rounded-full bg-rd-ok/10 px-2 py-0.5 text-rd-ok">{{ $t('rdCatalog.hosting.save', { pct: planSaving(plan) }) }}</UiText>
                      </UiStack>
                    </Transition>
                  </UiStack>
                  <UiStack v-else gap="none" class="mb-3">
                    <UiText size="inherit" :as="UiTextTag.Span" tone="inherit" weight="bold" class="text-xl text-rd-text">{{ $t('hosting.custom') }}</UiText>
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="mt-1 text-rd-muted">{{ $t('hosting.customContact') }}</UiText>
                  </UiStack>

                  <!-- Mini price list -->
                  <UiStack v-if="planCycles(plan).length > 1" gap="none" class="space-y-0.5">
                    <UiButton
                      v-for="c in planCycles(plan).slice(0, 4)"
                      :key="c.key"
                      variant="ghost"
                      size="sm"
                      full-width
                      class="justify-between rounded-lg px-3 py-1.5 text-xs transition-colors"
                      :class="c.key === selectedCycle
                        ? '!bg-rd-accent-soft !text-rd-accent font-semibold'
                        : '!text-rd-muted hover:!text-rd-text'"
                      :data-testid="`classic-hosting-mini-${c.key}`"
                      @click="selectedCycle = c.key"
                    >
                      <UiText :as="UiTextTag.Span" tone="inherit" size="inherit" weight="medium">{{ cycleLabel(c.key) }}</UiText>
                      <UiText :as="UiTextTag.Span" tone="inherit" size="inherit" weight="medium" class="font-mono">{{ c.price }}</UiText>
                    </UiButton>
                  </UiStack>
                </UiStack>

                <UiList v-if="planFeatures(plan).length" list-style="plain" class="relative space-y-2.5 mb-6 flex-1">
                  <UiListItem v-for="feature in planFeatures(plan)" :key="feature" class="flex items-start gap-2.5 text-sm text-rd-text">
                    <UiBlock as="span" class="mt-0.5 grid h-[18px] w-[18px] shrink-0 place-items-center rounded-full bg-rd-ok/12 text-rd-ok">
                      <Check :size="12" :stroke-width="3" />
                    </UiBlock>
                    {{ feature }}
                  </UiListItem>
                </UiList>

                <UiStack gap="sm" class="relative mt-auto">
                  <UiButton
                    :variant="cart.hasItem(plan.id, selectedCycle) ? 'secondary' : (isFeatured(plan) ? 'bare' : 'primary')"
                    full-width
                    size="lg"
                    class="rounded-xl font-semibold"
                    :class="{ 'rd-btn-brand': isFeatured(plan) && !cart.hasItem(plan.id, selectedCycle) }"
                    data-testid="classic-hosting-add"
                    @click="addToCart(plan)"
                  >
                    <Check v-if="cart.hasItem(plan.id, selectedCycle)" :size="16" :stroke-width="2.5" class="mr-2 rd-pop" />
                    <ShoppingCart v-else :size="16" :stroke-width="2" class="mr-2" />
                    {{ cart.hasItem(plan.id, selectedCycle) ? $t('hosting.inCart') : $t('hosting.addToCart') }}
                  </UiButton>
                  <UiButton
                    data-testid="classic-hosting-plan-select"
                    :to="localePath(siteHostingPlanPath(planSlug(plan)))"
                    variant="ghost"
                    full-width
                    class="group/details rounded-xl"
                  >
                    {{ $t('rdCatalog.hosting.details') }}
                    <ArrowRight :size="14" class="ml-1.5 transition-transform group-hover/details:translate-x-1" />
                  </UiButton>
                </UiStack>
              </UiCard>
            </UiScrollReveal>
          </UiBalancedGrid>

          <!-- Agency section -->
          <UiStack v-if="agencyPlan" gap="none" class="mb-10 sm:mb-16" data-testid="classic-hosting-agency">
            <UiStack align="center" gap="none" class="text-center mb-6">
              <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="block uppercase tracking-wider text-rd-muted">{{ $t('hosting.enterpriseSolutions') }}</UiText>
            </UiStack>

            <UiCard tone="bare" padding="none" class="rd-promo p-4 sm:p-6 md:p-8 [&_.text-rd-text]:!text-on-brand [&_.text-rd-muted]:!text-on-brand/75">
              <UiStack align="center" justify="between" gap="xl" class="lg:flex-row">
                <UiStack gap="none" class="flex-1 text-center lg:text-left">
                  <UiStack direction="row" align="center" gap="xs" class="inline-flex self-center lg:self-start px-2.5 py-1 rounded-lg bg-rd-accent-soft mb-4">
                    <CheckCircle :size="14" class="text-rd-accent" />
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="uppercase tracking-wider text-rd-accent">{{ $t('hosting.agencyBadge') }}</UiText>
                  </UiStack>
                  <UiHeading :level="UiHeadingLevel.H2" size="title" class="mb-3 text-2xl font-semibold text-rd-text md:text-3xl">
                    {{ formatPlanName(agencyPlan.name) }}
                  </UiHeading>
                  <!-- Interpolated, never `v-html`: the raw field is unsanitised operator HTML. -->
                  <UiText v-if="planSummary(agencyPlan)" tone="inherit" class="mb-5 max-w-[75ch] mx-auto lg:mx-0 leading-relaxed text-rd-muted">
                    {{ planSummary(agencyPlan) }}
                  </UiText>
                  <UiStack direction="row" wrap justify="center" gap="sm" class="lg:justify-start">
                    <UiStack
                      v-for="feature in planFeatures(agencyPlan).slice(0, 6)"
                      :key="feature"
                      direction="row"
                      align="center"
                      gap="xs"
                      class="text-xs md:text-sm text-on-brand bg-on-brand/10 px-3 py-2 rounded-lg border border-on-brand/20"
                    >
                      <Check :size="14" class="text-on-brand" />
                      {{ feature }}
                    </UiStack>
                  </UiStack>
                </UiStack>
                <UiStack align="center" gap="lg" class="w-full lg:w-[280px] lg:items-end text-center lg:text-right">
                  <UiStack gap="none">
                    <UiStack v-if="planPrice(agencyPlan, selectedCycle) !== null" direction="row" align="start" justify="center" gap="none" class="lg:justify-end gap-1 items-baseline">
                      <UiText v-if="activeCurrencyPrefix" size="inherit" :as="UiTextTag.Span" tone="inherit" weight="semibold" class="text-xl text-rd-muted">{{ activeCurrencyPrefix }}</UiText>
                      <UiText size="inherit" :as="UiTextTag.Span" tone="inherit" weight="bold" class="text-xl tabular-nums sm:text-5xl leading-none text-rd-text">
                        {{ formatAmount(planPrice(agencyPlan, selectedCycle)) }}
                      </UiText>
                      <UiText v-if="activeCurrencySuffix" size="inherit" :as="UiTextTag.Span" tone="inherit" weight="semibold" class="text-2xl ml-2 text-rd-muted">{{ activeCurrencySuffix }}</UiText>
                    </UiStack>
                    <UiText size="xs" tone="inherit" weight="medium" class="mt-2 uppercase tracking-wider text-rd-muted">/ {{ cycleLabel(selectedCycle) }}</UiText>
                  </UiStack>
                  <UiStack gap="md" class="w-full">
                    <UiButton variant="primary" size="lg" full-width data-testid="classic-hosting-agency-add" @click="addToCart(agencyPlan)">
                      {{ cart.hasItem(agencyPlan.id, selectedCycle) ? $t('hosting.inCart') : $t('hosting.addToCart') }}
                    </UiButton>
                    <UiLink data-testid="classic-hosting-agency-plan" :to="localePath(siteHostingPlanPath(planSlug(agencyPlan)))" tone="inherit" :underline="false" class="flex items-center justify-center gap-2 text-sm font-medium text-rd-accent hover:text-rd-accent group">
                      {{ $t('hosting.viewAllFeatures') }}
                      <ArrowRight :size="14" class="group-hover:translate-x-0.5 transition-transform" />
                    </UiLink>
                  </UiStack>
                </UiStack>
              </UiStack>
            </UiCard>
          </UiStack>

          <!-- Comparison table -->
          <UiScrollReveal v-if="comparable" id="compare-plans" class="mt-10 sm:mt-16 overflow-hidden" data-testid="classic-hosting-compare">
            <UiStack align="center" gap="none" class="text-center mb-8">
              <UiBlock as="span" class="rd-eyebrow mb-2">{{ $t('rdCatalog.hosting.compareCta') }}</UiBlock>
              <UiHeading :level="UiHeadingLevel.H2" size="title" class="mb-3 font-display !text-2xl !font-bold tracking-tight !text-rd-text md:!text-4xl">{{ $t('rdCatalog.hosting.compareTitle') }}</UiHeading>
              <UiText size="inherit" tone="inherit" class="max-w-[75ch] mx-auto text-rd-muted md:text-lg">{{ $t('rdCatalog.hosting.compareSubtitle') }}</UiText>
            </UiStack>

            <UiCard tone="bare" padding="none" class="rd-card relative overflow-hidden shadow-[var(--rd-shadow-2)]">
              <UiTable flush scrollable wide :density="UiTableDensity.Roomy" :label="$t('hosting.comparison.title')">
                <UiTableHead>
                  <UiTableRow :hoverable="false" class="bg-rd-surface-2">
                    <UiTableTh class="!text-xs font-semibold sticky left-0 bg-rd-surface-2 text-rd-text z-30 min-w-[140px] md:min-w-[260px]">
                      <UiStack direction="row" align="center" gap="xs">
                        <Server :size="16" class="text-rd-accent" />
                        {{ $t('hosting.comparison.feature') }}
                      </UiStack>
                    </UiTableTh>
                    <UiTableTh v-for="plan in comparedPlans" :key="plan.id" align="center" class="min-w-[120px]" :class="{ 'bg-rd-accent-soft': isFeatured(plan) }">
                      <UiText v-if="isFeatured(plan)" :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="mb-1 inline-flex items-center gap-1 text-xs uppercase tracking-normal sm:text-[10px] sm:tracking-wider text-rd-accent">
                        <Sparkles :size="10" />{{ $t('hosting.recommended') }}
                      </UiText>
                      <UiText size="xs" tone="inherit" weight="semibold" class="md:text-sm mb-1 text-rd-text leading-tight">
                        {{ formatPlanName(plan.name) }}
                      </UiText>
                      <UiText v-if="planPrice(plan, selectedCycle) !== null" size="xs" tone="inherit" weight="medium" class="text-xs tabular-nums text-rd-muted">
                        {{ formatMoney(planPrice(plan, selectedCycle), payerCurrency) }}
                      </UiText>
                    </UiTableTh>
                  </UiTableRow>
                </UiTableHead>
                <UiTableBody>
                  <!-- One row per specification line, aligned by the shared comparisonRows logic. -->
                  <UiTableRow v-for="row in comparisonRows" :key="row.label" group :data-testid="`classic-hosting-compare-row-${row.label}`">
                    <UiTableTd class="!text-xs md:!text-sm text-rd-muted font-medium sticky left-0 bg-rd-surface z-20 border-r border-rd-line">
                      {{ row.label }}
                    </UiTableTd>
                    <UiTableTd
                      v-for="(value, index) in row.values"
                      :key="`${row.label}-${comparedPlans[index]?.id ?? index}`"
                      align="center"
                      class="!text-xs md:!text-sm"
                      :class="[value ? 'text-rd-text' : 'text-rd-muted', { 'bg-rd-accent-soft': comparedPlans[index] && isFeatured(comparedPlans[index]) }]"
                    >
                      <!-- A plan that does not carry this line reads as absent, not as zero. -->
                      <UiText v-if="!value" :as="UiTextTag.Span" size="inherit" tone="inherit" class="inline-flex items-center justify-center gap-1 opacity-60">
                        <Minus :size="14" aria-hidden="true" />
                        <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="sr-only">{{ $t('hosting.comparison.notIncluded') }}</UiText>
                      </UiText>
                      <template v-else>{{ value }}</template>
                    </UiTableTd>
                  </UiTableRow>
                  <!-- Bottom action row -->
                  <UiTableRow :hoverable="false">
                    <UiTableTd class="sticky left-0 bg-rd-surface z-20 border-r border-rd-line" />
                    <UiTableTd v-for="plan in comparedPlans" :key="plan.id" align="center">
                      <UiButton
                        :variant="cart.hasItem(plan.id, selectedCycle) ? 'secondary' : 'primary'"
                        size="sm"
                        class="px-4 md:px-6 whitespace-nowrap"
                        data-testid="classic-hosting-compare-add"
                        @click="addToCart(plan)"
                      >
                        {{ cart.hasItem(plan.id, selectedCycle) ? $t('hosting.inCart') : $t('common.select') }}
                      </UiButton>
                    </UiTableTd>
                  </UiTableRow>
                </UiTableBody>
              </UiTable>
              <!-- Mobile scroll info -->
              <UiStack direction="row" align="center" justify="center" gap="xs" class="md:hidden py-3 bg-rd-surface-2 border-t border-rd-line">
                <ArrowRight :size="10" class="text-rd-muted" />
                <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="medium" class="uppercase tracking-wider text-rd-muted">{{ $t('common.scrollHorizontal') }}</UiText>
              </UiStack>
            </UiCard>
          </UiScrollReveal>
        </template>
      </UiContainer>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * ClassicHosting. The classic template's hosting page: hero, billing-cycle tabs, the free plan,
 * the plan grid, the agency plan and the comparison table, whose cells are each plan's own
 * catalogue feature lines.
 *
 * The catalogue is read through the catalogue store in the payer's own currency; prices are
 * formatted as sent, never converted. Cart actions go to the cart store.
 */

import { Server, CheckCircle, AlertCircle, ShoppingCart, Check, ArrowRight, Sparkles, Minus } from 'lucide-vue-next'
import { usePayerAsyncData } from '~/composables/usePayerAsyncData'
import CatalogRdHero from '~/components/catalog/RdHero.vue'
import { useCartStore } from '~/stores/cart'
import { useCurrencyStore } from '~/stores/currency'
import { useCatalogStore } from '~/stores/catalog'
import { HOSTING_GROUP_ID } from '~/constants/catalogGroup'
import { PRICING_CYCLES, PRICING_CYCLE_I18N_KEY, PRICING_CYCLE_MONTHS } from '~/constants/pricingCycle'
import { withCurrencyCode } from '~/utils/currencyCode'
import { formatMoney, formatMoneyDigits } from '~/utils/formatMoney'
import { cycleAmount, pricedCycles } from '~/utils/productFamilies'
import { parseDescription } from '~/utils/catalogGroups'
import { isFreePlan } from '~/utils/isFreePlan'
import { UiHeadingLevel, UiTableDensity, UiTextTag } from '~/utils/ui/enums'
import type { HostingPlan } from '~/types/hostingplan'
import type { SegmentedOption } from '~/types/segmentedoption'
import { PricingCycle } from '~/types/pricingcycle'
import type { PlanCard } from '~/types/plancard'
import type { ComparisonRow } from '~/types/comparisonrow'
import { isComparable } from '~/utils/comparisonRows'
import { siteHostingPlanPath } from '~/constants/siteRoutes'

/** Component props: the page's plan cards and the comparison rows aligned to them. */
const props = withDefaults(defineProps<{
  /** The plans in comparison-column order; each row value lines up with one. */
  plans?: PlanCard[]
  /** Specification rows built by `buildComparisonRows` in pages/hosting/index.vue. */
  comparisonRows?: ComparisonRow[]
}>(), { plans: () => [], comparisonRows: () => [] })

/** Fragment of a plan name that marks the agency plan; the catalogue has no flag for it. */
const AGENCY_NAME_MARKER = 'agency'

/**
 * Whether the plan is the one the operator marked as recommended. Only the first featured plan in
 * the list counts, so legacy data holding several still shows a single badge.
 *
 * @param plan - The plan.
 * @returns True for the featured plan.
 */
const isFeatured = (plan: HostingPlan): boolean => plan.id === catalogPlans.value.find(p => p.isFeatured === true)?.id

/** Translate function and the active locale. */
const { t, locale } = useI18n()

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

/** Cart store: adds plans and tells which are already in. */
const cart = useCartStore()

/** Currency store: which currency the payer is billed in. */
const currencyStore = useCurrencyStore()

/** Catalogue store: the hosting plans. */
const catalogStore = useCatalogStore()

onMounted(() => {
  currencyStore.init()
  currencyStore.load()
  cart.init()
})

/** The payer's currency to format and price with, never chosen by the page's language. */
const payerCurrency = computed(() => currencyStore.moneyCurrencyFor(currencyStore.payerCode))

/** Currency symbol shown before an amount, when the currency puts it there. */
const activeCurrencyPrefix = computed(() => payerCurrency.value.prefix ?? '')

/** What follows the digits of the large price: the currency's suffix and its code. */
const activeCurrencySuffix = computed(() => withCurrencyCode(payerCurrency.value.suffix ?? '', payerCurrency.value.code).trim())

/** Filter that picks the hosting group out of the catalogue. */
const hostingFilter = { gid: HOSTING_GROUP_ID }

/** The Nuxt instance, kept so a read that starts later still runs inside its context. */
const nuxtApp = useNuxtApp()

// The hosting plans are read in the payer's currency; the read runs again once `payerCode`
// resolves or changes, and `refresh` retries after a failure. The read runs inside the Nuxt
// context: during the server render the layout's own async setup interleaves with this page's,
// and a read that starts outside the context cannot reach the request (NUXT_E1001) and left the
// page on its error state.
/** Whether the plans are loading, and the retry action. */
const { pending, refresh } = await usePayerAsyncData('hosting:classic-plans', () => nuxtApp.runWithContext(() => catalogStore.loadProducts(hostingFilter)), {
  watch: [locale]
})

/** The store's failure sentence, shown in place of the plans. */
const error = computed(() => catalogStore.error)

/** All hosting plans. */
const catalogPlans = computed<HostingPlan[]>(() => catalogStore.productsFor(hostingFilter) as HostingPlan[])

/** Whether the plans share enough specification lines for the comparison table to add value. */
const comparable = computed(() => isComparable(props.comparisonRows))

/** The catalogue plans in the page's column order, so each column matches its row values. */
const comparedPlans = computed<HostingPlan[]>(() =>
  props.plans
    .map(card => catalogPlans.value.find(plan => plan.id === card.id))
    .filter((plan): plan is HostingPlan => plan !== undefined))

/**
 * Whether a plan is the agency one.
 *
 * @param plan - The plan.
 * @returns True when its name carries the agency marker.
 */
const isAgencyPlan = (plan: HostingPlan): boolean => plan.name.toLowerCase().includes(AGENCY_NAME_MARKER)

/** The free plan, shown in its own banner; free means a zero price, as in the catalogue store. */
const freePlan = computed(() => catalogPlans.value.find(p => isFreePlan(p.pricing)))

/** The agency plan, shown in its own banner. */
const agencyPlan = computed(() => catalogPlans.value.find(p => !isFreePlan(p.pricing) && isAgencyPlan(p)))

/** Every plan that is neither the free nor the agency one: the grid. */
const otherPlans = computed(() => catalogPlans.value.filter(p => !isFreePlan(p.pricing) && !isAgencyPlan(p)))

/** The billing cycle the prices are shown for. */
const selectedCycle = ref<PricingCycle>(PricingCycle.Monthly)

/**
 * Translated name of a billing cycle.
 *
 * @param cycle - The cycle.
 * @returns Its label.
 */
const cycleLabel = (cycle: PricingCycle): string =>
  t(`hosting.cycles.${PRICING_CYCLE_I18N_KEY[cycle]}`)

/**
 * The plan's price for one cycle, in the caller's own currency, as the API sent it.
 *
 * @param plan - The plan.
 * @param cycle - The billing cycle.
 * @returns The amount, or null when the plan carries no price for that cycle.
 */
const planPrice = (plan: HostingPlan, cycle: PricingCycle): number | null => cycleAmount(plan.pricing, cycle)

/** Cycles at least one plan is priced in: the segments of the cycle switch. */
const cycleOptions = computed<SegmentedOption<PricingCycle>[]>(() =>
  pricedCycles(catalogPlans.value, (plan, key) => planPrice(plan, key) !== null)
    .map(key => ({ value: key, label: cycleLabel(key), testid: `classic-hosting-cycle-${key}` })))

/**
 * Formats just the grouped digits of an amount (no currency symbol) for markup that renders
 * the symbol separately at a different size. Decimal count comes from the payer's own
 * currency configuration, never a locale guess.
 *
 * @param amount - The amount, or null.
 * @returns The grouped digits, or '' for null.
 */
const formatAmount = (amount: number | null): string => {
  if (amount === null) {
    return ''
  }
  return formatMoneyDigits(amount, payerCurrency.value.decimals)
}

/**
 * The plan's price for the selected cycle spread over its months, formatted; empty for a monthly cycle or no price.
 *
 * @param plan - The plan.
 * @returns The per-month figure, or ''.
 */
const monthlyEquivalent = (plan: HostingPlan): string => {
  const amount = planPrice(plan, selectedCycle.value)
  const months = PRICING_CYCLE_MONTHS[selectedCycle.value]
  if (amount === null || months <= 1) {
    return ''
  }
  return formatMoney(amount / months, payerCurrency.value)
}

/**
 * How much cheaper per month the selected cycle is than paying monthly, in whole percent; 0 when it is not cheaper.
 * Display only: the cart is always charged the cycle price the catalogue sent.
 *
 * @param plan - The plan.
 * @returns The saving in percent.
 */
const planSaving = (plan: HostingPlan): number => {
  const monthly = planPrice(plan, PricingCycle.Monthly)
  const amount = planPrice(plan, selectedCycle.value)
  const months = PRICING_CYCLE_MONTHS[selectedCycle.value]
  if (!monthly || amount === null || months <= 1) {
    return 0
  }
  const pct = Math.round((1 - amount / months / monthly) * 100)
  return pct > 0 ? pct : 0
}

/** The largest saving of the selected cycle across the plans, for the chip beside the cycle switch. */
const bestSaving = computed(() => Math.max(0, ...catalogPlans.value.map(planSaving)))

/**
 * Moves the card's pointer spotlight (`.rd-spot`) to the pointer.
 *
 * @param event - The pointer event on the card.
 */
const trackSpot = (event: PointerEvent): void => {
  const target = event.currentTarget as HTMLElement | null
  if (!target) {
    return
  }
  const box = target.getBoundingClientRect()
  target.style.setProperty('--rd-mx', `${event.clientX - box.left}px`)
  target.style.setProperty('--rd-my', `${event.clientY - box.top}px`)
}

/**
 * The cycles a plan is priced in, each with its formatted price: the mini price list.
 *
 * @param plan - The plan.
 * @returns One entry per priced cycle.
 */
const planCycles = (plan: HostingPlan): Array<{ key: PricingCycle; price: string }> =>
  PRICING_CYCLES
    .filter(key => planPrice(plan, key) !== null)
    .map(key => ({ key, price: formatMoney(planPrice(plan, key), payerCurrency.value) }))

/**
 * Leading prose of a plan's description.
 *
 * `ProductDto` sends no `shortdescription`; the copy sits at the head of `description`.
 *
 * @param plan - The plan being rendered.
 * @returns The summary sentence, or `''` for a plan whose copy is bullets only.
 */
const planSummary = (plan: HostingPlan): string => parseDescription(plan.description || '').summary

/**
 * Feature lines of a plan's description.
 *
 * The copy is HTML, so `parseDescription` unwraps the tags, separates the leading prose and
 * strips the bullet markers.
 *
 * @param plan - The plan being rendered.
 * @returns The feature lines, markers stripped.
 */
const planFeatures = (plan: HostingPlan): string[] => parseDescription(plan.description || '').features

/**
 * Fixes the operator's misspelling of "business" in a plan name.
 *
 * @param name - The plan name.
 * @returns The corrected name.
 */
const formatPlanName = (name: string): string => {
  if (!name) {
    return ''
  }
  return name.replace(/Businnes/g, 'Business').replace(/businnes/g, 'business')
}

/**
 * The URL slug of a plan's detail page.
 *
 * @param plan - The plan.
 * @returns The lowercase, dash-separated name.
 */
const planSlug = (plan: HostingPlan): string =>
  formatPlanName(plan.name || '').toLowerCase().replace(/\s+/g, '-').replace(/[^a-z0-9-]/g, '')

/**
 * Adds a plan to the cart at the selected cycle's price.
 *
 * @param plan - The plan to add; nothing happens without a price or a payer currency.
 */
const addToCart = (plan: HostingPlan): void => {
  const amount = planPrice(plan, selectedCycle.value)
  if (amount === null || !currencyStore.payerCode) {
    return
  }
  cart.addItem({
    pid: plan.id,
    name: plan.name,
    billingcycle: selectedCycle.value,
    cycleLabel: cycleLabel(selectedCycle.value),
    amount,
    currency: currencyStore.payerCode
  })
}
</script>
