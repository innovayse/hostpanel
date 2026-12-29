<template>
  <UiStack gap="none" class="rd-page pb-16 text-rd-text" data-testid="classic-checkout">
    <!-- Page header: the redesigned hero with the order steps -->
    <CatalogRdHero
      :eyebrow="$t('rdCatalog.checkout.eyebrow')"
      :title="$t('rdCatalog.checkout.title')"
      :subtitle="$t('rdCatalog.checkout.subtitle')"
      :trust="false"
      testid="classic-checkout-hero"
    >
      <CheckoutOrderSteps :current="checkoutStep" class="max-w-xl" />
    </CatalogRdHero>

    <!-- Main content -->
    <UiSection :contained="false" padding="md" class="relative">
      <UiContainer>
        <!-- Empty cart state -->
        <UiCard
          v-if="cart.isEmpty"
          padding="none"
          tone="bare"
          class="rd-card rd-rise mx-auto max-w-xl border-dashed py-10"
          data-testid="checkout-empty"
        >
          <UiEmptyState :icon="ShoppingCart" :title="$t('cart.empty')" :description="$t('cart.emptyDesc')">
            <UiButton :to="localePath(SITE_HOSTING_PATH)" variant="bare" size="lg" class="rd-btn-brand rounded-xl px-6" data-testid="checkout-browse">
              {{ $t('cart.browseHosting') }}
            </UiButton>
          </UiEmptyState>
        </UiCard>

        <!-- Checkout grid -->
        <UiGrid v-else cols="1" gap="xl" class="items-start lg:grid-cols-12" data-testid="checkout-grid">
          <!-- Left column: steps -->
          <UiStack gap="lg" class="lg:col-span-7">
            <!-- Account section -->
            <UiCard padding="none" tone="bare" class="rd-card rd-rise p-4 sm:p-6 md:p-8" data-testid="checkout-account">
              <UiStack direction="row" align="center" gap="md" class="mb-6">
                <UiBlock as="span" class="relative grid h-11 w-11 shrink-0 place-items-center rounded-xl" :class="isLoggedIn ? 'bg-rd-ok text-on-brand' : 'rd-btn-brand'">
                  <Check v-if="isLoggedIn" :size="20" :stroke-width="3" class="rd-pop" />
                  <User v-else :size="20" :stroke-width="2" />
                </UiBlock>
                <UiStack gap="none">
                  <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="rd-eyebrow">{{ $t('rdCatalog.checkout.stepAccount') }}</UiText>
                  <UiHeading :level="UiHeadingLevel.H3" size="subsection" class="!text-lg !font-semibold !text-rd-text">{{ $t('checkout.account') }}</UiHeading>
                  <UiText size="sm" tone="inherit" class="text-rd-muted">{{ $t('checkout.identifyPrompt') }}</UiText>
                </UiStack>
              </UiStack>

              <!-- Signed-in state -->
              <UiStack
                v-if="isLoggedIn"
                direction="row"
                align="center"
                justify="between"
                gap="md"
                class="rounded-xl border border-rd-line bg-rd-surface-2 p-4"
                data-testid="checkout-signed-in"
              >
                <UiStack direction="row" align="center" gap="md">
                  <UiStack direction="row" align="center" justify="center" gap="none" class="h-9 w-9 rounded-full bg-tint-green text-status-green">
                    <CheckCircle :size="18" />
                  </UiStack>
                  <UiStack gap="none">
                    <UiText size="sm" weight="semibold">{{ $t('checkout.loggedInAs') }}</UiText>
                    <UiText size="sm" tone="success" data-testid="checkout-user-email">{{ userEmail }}</UiText>
                  </UiStack>
                </UiStack>
                <UiButton variant="ghost" size="sm" class="text-xs font-semibold" data-testid="checkout-not-you" @click="handleLogout">
                  {{ $t('checkout.notYou') }}
                </UiButton>
              </UiStack>

              <!-- Guest form -->
              <UiStack v-else gap="lg" data-testid="checkout-guest-form">
                <UiStack direction="row" align="center" gap="sm" class="rounded-xl border border-rd-line bg-rd-surface-2 p-4">
                  <Info :size="16" class="shrink-0 text-rd-accent" />
                  <UiText size="sm" tone="inherit" class="text-rd-muted">
                    {{ $t('checkout.guestNotice') }}
                    <UiLink :to="localePath(CLIENT_LOGIN_PATH)" tone="inherit" class="ml-1 font-semibold text-rd-accent hover:underline" :underline="false" data-testid="checkout-sign-in">
                      {{ $t('checkout.signIn') }}
                    </UiLink>
                  </UiText>
                </UiStack>

                <UiGrid cols="2" gap="lg">
                  <UiInput
                    v-model="form.firstname"
                    :label="$t('checkout.fields.firstname')"
                    :placeholder="$t('checkout.placeholders.firstname')"
                    required
                    testid="checkout-firstname"
                  />
                  <UiInput
                    v-model="form.lastname"
                    :label="$t('checkout.fields.lastname')"
                    :placeholder="$t('checkout.placeholders.lastname')"
                    required
                    testid="checkout-lastname"
                  />
                </UiGrid>

                <UiInput
                  v-model="form.email"
                  type="email"
                  :label="$t('checkout.fields.email')"
                  :placeholder="$t('checkout.placeholders.email')"
                  required
                  testid="checkout-email"
                />

                <UiGrid cols="2" gap="lg">
                  <UiInput
                    v-model="form.password"
                    type="password"
                    :label="$t('checkout.fields.password')"
                    :placeholder="$t('checkout.placeholders.password')"
                    required
                    testid="checkout-password"
                  />
                  <UiPhoneInput
                    v-model="form.phonenumber"
                    testid="checkout-phone"
                    :label="$t('checkout.fields.phonenumber')"
                    required
                  />
                </UiGrid>

                <UiSelect
                  :model-value="currencyStore.payerCode ?? undefined"
                  :label="$t('cart.currency.label')"
                  :placeholder="$t('cart.currency.placeholder')"
                  :options="currencyOptions"
                  testid="checkout-currency"
                  @update:model-value="value => changeGuestCurrency(String(value))"
                />
              </UiStack>
            </UiCard>

            <!-- The registry's extra values for each domain registration or transfer -->
            <CheckoutDomainFields />

            <!-- Who pays the order -->
            <UiCard padding="none" tone="bare" class="rd-card rd-rise p-4 sm:p-6 md:p-8">
              <CheckoutPayerBlock
                v-model:selection="payerSelection"
                :account="payerAccount"
                :completable="payerCompletable"
                :errors="payerErrors"
                :disabled="!mayPlaceOrders || submitting"
                :locked-link="payerLockedLink"
                testid="checkout-payer"
              />
            </UiCard>

            <!-- Who holds the roles of the domains in the order -->
            <UiCard v-if="asksDomainContacts" padding="none" tone="bare" class="rd-card rd-rise p-4 sm:p-6 md:p-8">
              <CheckoutDomainContactsBlock
                v-model:selection="domainContactsSelection"
                :owner="domainContactsOwner"
                :errors="fieldErrors"
                :disabled="!mayPlaceOrders || submitting"
                :locked="domainContactsLocked"
                testid="checkout-domain-contacts"
              />
            </UiCard>

            <!-- Payment method section -->
            <UiCard padding="none" tone="bare" class="rd-card rd-rise p-4 sm:p-6 [animation-delay:120ms] md:p-8" data-testid="checkout-payment">
              <UiStack direction="row" align="center" gap="md" class="mb-6">
                <UiBlock as="span" class="grid h-11 w-11 shrink-0 place-items-center rounded-xl transition-all duration-500" :class="selectedMethod ? 'bg-rd-ok text-on-brand' : 'bg-rd-accent-soft text-rd-accent'">
                  <Check v-if="selectedMethod" :size="20" :stroke-width="3" class="rd-pop" />
                  <CreditCard v-else :size="20" :stroke-width="2" />
                </UiBlock>
                <UiStack gap="none">
                  <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="rd-eyebrow">{{ $t('rdCatalog.checkout.stepPayment') }}</UiText>
                  <UiHeading :level="UiHeadingLevel.H3" size="subsection" class="!text-lg !font-semibold !text-rd-text">{{ $t('checkout.paymentMethod') }}</UiHeading>
                  <UiText size="sm" tone="inherit" class="text-rd-muted">{{ $t('checkout.choosePayment') }}</UiText>
                </UiStack>
              </UiStack>

              <UiAlert v-if="!mayPlaceOrders" variant="warning" data-testid="checkout-permission-denied">
                {{ $t('checkout.permissionDenied') }}
              </UiAlert>

              <UiGrid v-if="methodsPending" cols="2" gap="sm" data-testid="checkout-methods-loading">
                <UiBlock v-for="i in 3" :key="i" as="span" class="rd-shimmer block h-16 !rounded-xl" />
              </UiGrid>

              <UiText v-else-if="!paymentMethods.length" tone="subtle" class="rounded-xl border border-dashed border-rd-line p-4 sm:p-6 text-center" data-testid="checkout-no-methods">
                {{ $t('checkout.noPaymentMethods') }}
              </UiText>

              <UiGrid v-else cols="2" gap="md" data-testid="checkout-methods">
                <CheckoutGatewayOption
                  v-for="method in paymentMethods"
                  :key="method.module"
                  v-model="selectedMethod"
                  :method="method"
                  :amount="cart.items.length ? cart.total(currencyStore.payerCode) : 0"
                  :currency="currencyStore.payerCode"
                  :disabled="!mayPlaceOrders"
                  name="payment-method"
                  :testid="`checkout-method-${method.module}`"
                  active-class="border-rd-accent bg-rd-accent-soft shadow-[var(--rd-glow)] scale-[1.01]"
                  idle-class="border-rd-line bg-rd-surface hover:border-rd-accent-edge hover:-translate-y-0.5 transition-all"
                  accent-class="text-rd-accent"
                  muted-class="text-rd-muted"
                />
              </UiGrid>

              <CheckoutSaveOption
                v-if="canSaveForRenewals"
                v-model="saveForRenewals"
                :disabled="!mayPlaceOrders || submitting"
                class="mt-4"
                testid="checkout-save-for-renewals"
              />
            </UiCard>
          </UiStack>

          <!-- Right column: summary. A raised card with the brand gradient rule on top, readable in both modes. -->
          <UiStack :as="UiStackTag.Aside" gap="lg" class="lg:sticky lg:top-24 lg:col-span-5">
            <UiCard
              padding="none"
              tone="bare"
              class="rd-card rd-rise relative overflow-hidden p-4 sm:p-6 shadow-[var(--rd-shadow-3)] [animation-delay:200ms] md:p-8"
              data-testid="checkout-summary"
            >
              <UiBlock as="span" class="pointer-events-none absolute inset-x-0 top-0 h-1 bg-[image:var(--rd-grad)]" aria-hidden="true" data-testid="checkout-summary-rule" />
              <UiHeading :level="UiHeadingLevel.H3" size="subsection" class="mb-6 flex items-center gap-3 !text-lg !font-semibold !text-rd-text">
                <Receipt :size="20" class="text-rd-accent" />
                {{ $t('checkout.yourOrder') }}
              </UiHeading>

              <UiAlert v-if="staleItems.length" variant="warning" class="mb-4" data-testid="checkout-stale">
                {{ $t('cart.staleCurrencyNotice') }}
              </UiAlert>

              <UiStack gap="sm" class="mb-6">
                <UiStack
                  v-for="item in cart.itemsInCurrency(currencyStore.payerCode)"
                  :key="item.pid"
                  direction="row"
                  align="start"
                  justify="between"
                  gap="md"
                  class="rounded-xl bg-rd-surface-2 p-3 transition-colors hover:bg-rd-surface-3"
                  data-testid="checkout-item"
                >
                  <UiStack direction="row" align="center" gap="sm">
                    <UiBlock as="span" class="grid h-9 w-9 shrink-0 place-items-center rounded-lg bg-rd-accent-soft text-rd-accent">
                      <Server :size="18" />
                    </UiBlock>
                    <UiStack gap="none">
                      <UiText size="sm" tone="inherit" weight="semibold" truncate class="w-32 md:w-full">{{ item.name }}</UiText>
                      <UiText size="xs" tone="inherit" class="mt-0.5 text-rd-muted">{{ item.cycleLabel }}</UiText>
                    </UiStack>
                  </UiStack>
                  <UiText size="sm" tone="inherit" weight="semibold" class="whitespace-nowrap">{{ itemPrice(item) }}</UiText>
                </UiStack>
              </UiStack>

              <!-- Total divider -->
              <UiDivider class="my-5" />

              <CheckoutBundleSummary :name="bundleName" :offer="bundleOffer" :discount="bundleDiscount" class="mb-4" />

              <UiStack direction="row" align="center" justify="between" gap="none" class="mb-6">
                <UiText tone="inherit" weight="medium" class="text-rd-muted">{{ $t('cart.total') }}</UiText>
                <UiText :as="UiTextTag.Span" tone="inherit" weight="bold" class="rd-grad-text font-display text-xl tabular-nums sm:text-3xl" data-testid="checkout-total">{{ totalLabel }}</UiText>
              </UiStack>

              <CheckoutChargeNotice :method="chosenMethod" :amount="orderTotal" :currency="currencyStore.payerCode" class="mb-5" />

              <!-- Error box -->
              <UiAlert v-if="orderError" variant="error" class="mb-6 animate-shake" data-testid="checkout-error">
                {{ orderError }}
              </UiAlert>

              <!-- Submit. Disabled with no method selected: the gateway list came back
                   empty because every gateway is switched off in the admin. -->
              <UiButton
                variant="bare"
                size="md"
                full-width
                :loading="submitting"
                :disabled="cart.isEmpty || !selectedMethod || !mayPlaceOrders"
                class="rd-btn-brand !h-12 rounded-xl font-semibold disabled:cursor-not-allowed disabled:opacity-50 disabled:shadow-none"
                data-testid="checkout-submit"
                @click="submitOrder"
              >
                <Lock v-if="!submitting" :size="18" class="mr-2" />
                {{ $t('checkout.placeOrder') }}
              </UiButton>
              <CheckoutSubmitHint :message="submittingHint" />

              <UiText size="xs" tone="inherit" weight="medium" class="mt-5 flex items-center justify-center gap-2 text-rd-muted">
                <ShieldCheck :size="14" class="text-status-green" />
                {{ $t('cart.secureCheckout') }}
              </UiText>
            </UiCard>

            <!-- Help card -->
            <UiCard padding="md" tone="bare" class="rd-card rd-lift" data-testid="checkout-help">
              <UiStack direction="row" align="center" gap="md">
                <UiBlock as="span" class="grid h-10 w-10 place-items-center rounded-xl bg-rd-surface-2 text-rd-muted">
                  <HelpCircle :size="20" />
                </UiBlock>
                <UiStack gap="none">
                  <UiText size="sm" weight="semibold">{{ $t('checkout.needHelp') }}</UiText>
                  <UiText size="xs" tone="inherit" class="text-rd-muted">{{ $t('checkout.supportAlways') }}</UiText>
                </UiStack>
                <UiLink :to="localePath(SITE_CONTACT_PATH)" tone="primary" :underline="false" class="ml-auto text-xs font-semibold" data-testid="checkout-contact">
                  {{ $t('checkout.contactUs') }}
                </UiLink>
              </UiStack>
            </UiCard>
          </UiStack>
        </UiGrid>
      </UiContainer>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * ClassicCheckout. The classic template's checkout: the account step (signed-in summary or
 * guest form), the payment-method step with the card form, and the order summary with the
 * submit button.
 *
 * Drawn with the redesign tokens: the `rd-*` hero with the order steps, `rd-card` panels, one
 * accent for icons and the selected method, the brand gradient only on the summary rule, the total
 * and the submit button.
 *
 * The order flow lives in `stores/checkout.ts`, shared with the other checkout template; this
 * glue around it (guest form, card element reference, router) is `composables/useCheckoutPage.ts`,
 * shared with the other checkout template.
 */
import {
  CreditCard, ShoppingCart, Server, CheckCircle, User,
  Lock, ShieldCheck, Info, Receipt, HelpCircle, Check
} from 'lucide-vue-next'
import { CLIENT_LOGIN_PATH } from '~/constants/clientRoutes'
import { UiHeadingLevel, UiStackTag, UiTextTag } from '~/utils/ui/enums'
import { useCheckoutPage } from '~/composables/useCheckoutPage'
import CheckoutChargeNotice from '~/components/checkout/ChargeNotice.vue'
import CheckoutDomainContactsBlock from '~/components/checkout/DomainContactsBlock.vue'
import CheckoutPayerBlock from '~/components/checkout/PayerBlock.vue'
import { SITE_CONTACT_PATH, SITE_HOSTING_PATH } from '~/constants/siteRoutes'

/** State and actions of the checkout flow, shared with the other checkout template. */
const {
  localePath,
  cart,
  currencyStore,
  isLoggedIn,
  mayPlaceOrders,
  staleItems,
  totalLabel,
  bundleName,
  bundleOffer,
  bundleDiscount,
  submittingHint,
  paymentMethods,
  selectedMethod,
  chosenMethod,
  orderTotal,
  saveForRenewals,
  canSaveForRenewals,
  submitting,
  orderError,
  itemPrice,
  currencyOptions,
  changeGuestCurrency,
  methodsPending,
  userEmail,
  handleLogout,
  form,
  payerSelection,
  payerAccount,
  payerCompletable,
  payerErrors,
  payerLockedLink,
  fieldErrors,
  asksDomainContacts,
  domainContactsSelection,
  domainContactsOwner,
  domainContactsLocked,
  submitOrder
} = await useCheckoutPage()

/** Index of the order step shown in the hero (cart, details, payment, done): details until a payment method is chosen. */
const checkoutStep = computed(() => (selectedMethod.value ? 2 : 1))
</script>
