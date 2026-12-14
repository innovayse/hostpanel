<template>
  <UiStack align="center" justify="center" gap="none" class="rd-page relative min-h-[70dvh] overflow-hidden px-4 py-10 sm:py-16" data-testid="payment-result">
    <UiBlock as="span" class="rd-grid-bg" aria-hidden="true" />
    <UiBlock
as="span"
      class="pointer-events-none absolute left-1/2 top-1/3 h-[420px] w-full max-w-[420px] -translate-x-1/2 -translate-y-1/2 rounded-full blur-3xl transition-colors duration-700"
      :class="glowClass"
      aria-hidden="true"
    />
    <!-- Result card: an intrinsically small card, not page layout. -->
    <UiCard tone="bare" padding="xl" class="rd-card rd-rise relative w-full max-w-md overflow-hidden text-center shadow-[var(--rd-shadow-3)]">
      <UiBlock as="span" class="pointer-events-none absolute inset-x-0 top-0 h-1" :class="barClass" aria-hidden="true" />
      <!-- Verifying -->
      <template v-if="state === GatewayPaymentState.Verifying">
        <UiBlock as="span" class="relative mx-auto mb-4 grid h-20 w-20 place-items-center">
          <UiBlock as="span" class="absolute inset-0 animate-ping rounded-full bg-rd-accent-soft motion-reduce:animate-none" aria-hidden="true" />
          <Loader2
            :size="40"
            class="relative text-rd-accent animate-spin"
            role="status"
            aria-busy="true"
            :aria-label="$t('ui.loading')"
            data-testid="payment-verifying"
          />
        </UiBlock>
        <UiText tone="inherit" class="text-rd-muted">{{ $t('rdCatalog.payment.verifying') }}</UiText>
      </template>

      <!-- Paid -->
      <template v-else-if="state === GatewayPaymentState.Paid">
        <UiBlock as="span" class="result-mark is-ok mx-auto mb-5" aria-hidden="true">
          <CircleCheck :size="88" :stroke-width="1.6" class="result-icon" />
          <UiBlock v-for="i in 8" :key="i" as="span" class="result-spark" :class="`spark-${i}`" />
        </UiBlock>
        <UiText size="xs" tone="inherit" class="rd-eyebrow mb-1 !text-rd-ok">{{ $t('rdCatalog.payment.paidLead') }}</UiText>
        <UiHeading :level="1" size="subsection" class="font-display !text-2xl !font-bold mb-2" data-testid="payment-title">{{ $t('paymentResult.successTitle') }}</UiHeading>
        <UiText tone="muted" class="mb-8">{{ $t('paymentResult.successBody') }}</UiText>
        <UiButton variant="bare" :to="continueTarget" size="lg" class="rd-btn-brand group rounded-xl px-8 font-bold" data-testid="payment-continue">
          {{ orderId ? $t('common.continue') : $t('invoicePay.viewInvoice') }}
          <ArrowRight :size="16" class="ml-2 transition-transform group-hover:translate-x-1" />
        </UiButton>
      </template>

      <!-- Pending -->
      <template v-else-if="state === GatewayPaymentState.Pending">
        <UiBlock as="span" class="mx-auto mb-5 grid h-20 w-20 place-items-center rounded-full bg-rd-warn/12 text-rd-warn rd-pop">
          <Clock :size="40" class="rd-float" />
        </UiBlock>
        <UiHeading :level="1" size="subsection" class="font-display !text-2xl !font-bold mb-2" data-testid="payment-title">{{ $t('paymentResult.pendingTitle') }}</UiHeading>
        <UiText tone="muted" :class="failureMessage ? 'mb-2' : 'mb-8'">{{ $t('paymentResult.pendingBody') }}</UiText>
        <UiText v-if="failureMessage" tone="muted" class="mb-8" data-testid="payment-failure-reason">{{ failureMessage }}</UiText>
        <UiButton variant="subtle" size="lg" class="font-bold" :disabled="checking" data-testid="payment-retry" @click="check">
          {{ $t('common.refresh') }}
        </UiButton>
      </template>

      <!-- Declined -->
      <template v-else-if="state === GatewayPaymentState.Declined">
        <UiBlock as="span" class="result-mark is-bad mx-auto mb-5" aria-hidden="true">
          <CircleX :size="88" :stroke-width="1.6" class="result-icon" />
        </UiBlock>
        <UiText size="xs" tone="inherit" class="rd-eyebrow mb-1 !text-rd-bad">{{ $t('rdCatalog.payment.declinedLead') }}</UiText>
        <UiHeading :level="1" size="subsection" class="font-display !text-2xl !font-bold mb-2" data-testid="payment-title">{{ $t('paymentResult.declinedTitle') }}</UiHeading>
        <UiText tone="muted" :class="failureMessage ? 'mb-2' : 'mb-8'">{{ $t('paymentResult.declinedBody') }}</UiText>
        <UiText v-if="failureMessage" tone="muted" class="mb-8" data-testid="payment-failure-reason">{{ failureMessage }}</UiText>
        <UiButton variant="subtle" size="lg" :to="retryTarget" class="font-bold" data-testid="payment-try-again">
          {{ $t('common.retry') }}
        </UiButton>
      </template>

      <!-- Missing: the URL carried neither ?order= nor ?invoice=, so there is nothing to check
           and nothing to retry; copy and layout must not imply a payment attempt exists. -->
      <template v-else-if="state === GatewayPaymentState.Missing">
        <UiBlock as="span" class="mx-auto mb-5 grid h-20 w-20 place-items-center rounded-full bg-rd-warn/12 text-rd-warn rd-pop">
          <AlertTriangle :size="38" />
        </UiBlock>
        <UiHeading :level="1" size="subsection" class="font-display !text-2xl !font-bold mb-2" data-testid="payment-title">{{ $t('paymentResult.missingTitle') }}</UiHeading>
        <UiText tone="muted" class="mb-8">{{ $t('paymentResult.missingBody') }}</UiText>
        <UiButton variant="subtle" size="lg" :to="localePath(CLIENT_INVOICES_PATH)" class="font-bold" data-testid="payment-invoices">
          {{ $t('paymentResult.viewInvoices') }}
        </UiButton>
      </template>

      <!-- Unknown: the completion check could not be reached or parsed; no financial outcome is asserted. -->
      <template v-else>
        <UiBlock as="span" class="mx-auto mb-5 grid h-20 w-20 place-items-center rounded-full bg-rd-warn/12 text-rd-warn rd-pop">
          <AlertTriangle :size="38" />
        </UiBlock>
        <UiHeading :level="1" size="subsection" class="font-display !text-2xl !font-bold mb-2" data-testid="payment-title">{{ $t('paymentResult.unknownTitle') }}</UiHeading>
        <UiText tone="muted" class="mb-8">{{ $t('paymentResult.unknownBody') }}</UiText>
        <UiButton variant="subtle" size="lg" class="font-bold" :disabled="checking" data-testid="payment-retry" @click="check">
          {{ $t('common.refresh') }}
        </UiButton>
        <UiLink tone="primary" :to="statusTarget" :underline="false" class="block mt-4 text-sm hover:underline" testid="payment-status">
          {{ orderId ? $t('common.continue') : $t('invoicePay.viewInvoice') }}
        </UiLink>
      </template>
    </UiCard>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * Landing page for hosted-gateway returnUrl redirects.
 * Reads ?order=<id> (checkout flow, anonymous) or ?invoice=<id> (invoice pay flow,
 * authenticated) and verifies the payment against the backend. The other query parameters of the
 * return request go along: the backend hands them to a plugin that completes a payment from them
 * (a browser step) and then pulls the authoritative status from the bank.
 */
import { CLIENT_INVOICES_PATH, clientInvoicePayPath, clientOrderSuccessPath } from '~/constants/clientRoutes'
import { AlertTriangle, ArrowRight, CircleCheck, CircleX, Clock, Loader2 } from 'lucide-vue-next'
import { useCartStore } from '~/stores/cart'
import { useCurrencyStore } from '~/stores/currency'
import { useInvoicePaymentStore } from '~/stores/invoicepayment'
import { GatewayPaymentState } from '~/types/gatewaypaymentstate'
import { PaymentTarget } from '~/types/paymenttarget'
import { returnParametersOf } from '~/utils/paymentReturn'
import { queryId } from '~/utils/queryId'

/** The current route. */
const route = useRoute()
/** Prefixes a path with the active language. */
const localePath = useLocalePath()
/** Translation helpers and the active language. */
const { t } = useI18n()
/** The invoice payment store, which verifies a hosted-gateway payment. */
const paymentStore = useInvoicePaymentStore()
/** The currency store: the payer's currency decides which cart lines the paid order held. */
const currencyStore = useCurrencyStore()
/** The cart, emptied once a checkout payment is confirmed. */
const cart = useCartStore()
/** Reads and forgets the token an order was placed with, and the invoice it was billed on. */
const { recall: recallPaymentToken, recallInvoiceId, forget: forgetPaymentToken } = useOrderPaymentToken()

/** The order id from `?order=`, when the payer came from checkout and the value is one whole number. */
const orderId = computed(() => queryId(route.query.order))

/** The invoice id from `?invoice=`, when the payer came from the invoice pay flow and the value is one whole number. */
const invoiceId = computed(() => queryId(route.query.invoice))

/**
 * Whether the address carries nothing to check: no id at all, or an id that is repeated or not a
 * whole number. Such an address is treated as missing rather than partly trusted.
 */
const addressUnusable = computed(() =>
  (!orderId.value && !invoiceId.value) ||
  (route.query.order !== undefined && !orderId.value) ||
  (route.query.invoice !== undefined && !invoiceId.value))

/**
 * The invoice a declined payment is retried against: the one in the address, or for an order the
 * one it was billed on, read from the stored entry before it is dropped.
 */
const retryInvoiceId = ref<string | undefined>(undefined)

/**
 * Where the check stands. `Unknown` means no authoritative answer could be had from the backend
 * (network error, timeout, proxy failure) and is distinct from `Declined`, which is only ever set
 * when the backend itself reported that state. `Missing` means the URL never carried an id to
 * check in the first place, so there is no payment attempt to retry and the copy and buttons must
 * not imply one exists. Copy that asserts a financial outcome only shows for confirmed states.
 */
const state = ref<GatewayPaymentState>(GatewayPaymentState.Verifying)

/**
 * The sentence that says why the gateway did not take the payment, from the backend's gateway-neutral
 * reason; empty when it gave none. The gateway's own text never reaches this page.
 */
const failureMessage = computed(() =>
  paymentStore.verifiedFailureReason ? t(`paymentResult.failureReasons.${paymentStore.verifiedFailureReason}`) : '')

/** The soft glow behind the card, coloured by the outcome. */
const glowClass = computed(() => {
  if (state.value === GatewayPaymentState.Paid) {
    return 'bg-rd-ok/15'
  }
  if (state.value === GatewayPaymentState.Declined) {
    return 'bg-rd-bad/12'
  }
  if (state.value === GatewayPaymentState.Verifying) {
    return 'bg-rd-accent-soft'
  }
  return 'bg-rd-warn/10'
})

/** The thin bar on the card's top edge, coloured by the outcome. */
const barClass = computed(() => {
  if (state.value === GatewayPaymentState.Paid) {
    return 'bg-rd-ok'
  }
  if (state.value === GatewayPaymentState.Declined) {
    return 'bg-rd-bad'
  }
  if (state.value === GatewayPaymentState.Verifying) {
    return 'bg-[image:var(--rd-grad)]'
  }
  return 'bg-rd-warn'
})

/** Whether a check request is in flight; the retry buttons are disabled meanwhile. */
const checking = ref(false)

/**
 * Whether the order that was just paid held only digital goods, read from the cart before it is
 * emptied: the confirmation then offers no hosting setup.
 */
const orderWasDigital = ref(false)

/**
 * Where the primary button leads after a successful payment. An order's number is the one the
 * backend answered with, never built here from the id: the prefix and padding are the operator's.
 */
const continueTarget = computed(() =>
  orderId.value
    ? localePath(clientOrderSuccessPath({ order: paymentStore.verifiedOrderNumber, digital: orderWasDigital.value }))
    : localePath(`${CLIENT_INVOICES_PATH}/${invoiceId.value}`))

/**
 * Where to send the payer to retry after a declined payment: paying the same invoice again, never
 * a fresh cart, since the order already exists. Without a known invoice the invoice list is the
 * place the unpaid one can be found.
 */
const retryTarget = computed(() => {
  const invoice = invoiceId.value ?? retryInvoiceId.value
  return invoice ? localePath(clientInvoicePayPath(invoice)) : localePath(CLIENT_INVOICES_PATH)
})

/**
 * Where to send the payer from the unknown state to check on the order or invoice themselves: a
 * read-only view, not a "pay again" link, since we do not know whether the payment succeeded.
 */
const statusTarget = computed(() =>
  invoiceId.value ? localePath(`${CLIENT_INVOICES_PATH}/${invoiceId.value}`) : localePath(CLIENT_INVOICES_PATH))

/** Calls the matching complete endpoint and updates the view state. */
const check = async (): Promise<void> => {
  // `onMounted` below already refuses to call this when neither id is present, but that
  // guarantee lives in another function and the compiler cannot carry it here, where the invoice
  // branch would otherwise post to `/invoices/undefined/gateway-payment/complete`. The check is
  // restated rather than asserted away so the two cannot drift apart.
  const target = orderId.value ? PaymentTarget.Order : PaymentTarget.Invoice
  const id = orderId.value ?? invoiceId.value
  if (!id || addressUnusable.value) {
    state.value = GatewayPaymentState.Missing
    checking.value = false
    return
  }

  // An order is paid for without an account, so the backend authorises this call with the token
  // the order was placed with rather than a credential. An invoice is the caller's own and needs
  // none. A missing token is not special-cased: the request is made either way and the backend
  // answers as it would for an order that does not exist, the same answer it gives anyone
  // guessing at ids.
  const paymentToken = target === PaymentTarget.Order ? recallPaymentToken(id) : undefined
  if (target === PaymentTarget.Order) {
    const billedInvoice = recallInvoiceId(id)
    retryInvoiceId.value = billedInvoice === undefined ? undefined : String(billedInvoice)
  }

  checking.value = true
  // What the gateway returned the payer with goes along: a plugin that finishes a payment from it (a browser step) is
  // handed the parameters before the backend reads the status. The retry button sends the same ones, which a plugin answers idempotently.
  const result = await paymentStore.verifyGatewayPayment(target, id, paymentToken, returnParametersOf(route.query))
  state.value = result
  if (target === PaymentTarget.Order && result === GatewayPaymentState.Paid) {
    // The cart was kept while the payer was at the bank so a declined payment loses nothing; it is
    // emptied only now that the payment is confirmed, after noting whether it held only digital goods.
    orderWasDigital.value = cart.onlyDigital(currencyStore.payerCode)
    cart.clear()
  }
  if (target === PaymentTarget.Order && result !== GatewayPaymentState.Pending && result !== GatewayPaymentState.Unknown) {
    // Settled one way or the other: the token has done its job and should not sit in the browser
    // afterwards. A pending payment keeps it so a retry can still verify, and so does an unknown
    // outcome: the store reports a failure to get an answer as `Unknown`, and the payer may need
    // the token to check again.
    forgetPaymentToken(id)
  }
  checking.value = false
}

onMounted(() => {
  if (addressUnusable.value) {
    // Nothing to verify: do not call check(), which would fall through to the invoice branch
    // with an undefined id and request /invoices/undefined.
    state.value = GatewayPaymentState.Missing
    return
  }
  check()
})

// `t` is resolved here, at the top of setup, and not inside the computed below. A `useNuxtApp()`
// call in the getter runs when the head is resolved rather than during setup, by which point the
// Nuxt instance context is gone: server-side that threw "[nuxt] instance unavailable" and turned
// this whole page into a 500.
useHead({ title: computed(() => t('paymentResult.title')) })
</script>

<style scoped>
/* The outcome mark: a ring that draws itself, then the check (or the two strokes of the cross), then a pop. */
.result-mark {
  position: relative;
  display: block;
  width: 88px;
  height: 88px;
  animation: result-pop 0.5s cubic-bezier(0.34, 1.4, 0.64, 1) 0.9s both;
}

.result-mark.is-ok {
  color: var(--rd-ok);
}

.result-mark.is-bad {
  color: var(--rd-bad);
  animation-name: result-shake;
  animation-duration: 0.5s;
  animation-timing-function: ease-in-out;
}

/* The library icon's ring draws itself first, then its check or the two strokes of the cross, one after the other. */
.result-icon :deep(circle) {
  stroke-dasharray: 64;
  stroke-dashoffset: 64;
  animation: result-draw 0.6s cubic-bezier(0.65, 0, 0.45, 1) forwards;
}

.result-icon :deep(path) {
  stroke-dasharray: 16;
  stroke-dashoffset: 16;
  animation: result-draw 0.35s cubic-bezier(0.65, 0, 0.45, 1) 0.55s forwards;
}

.result-icon :deep(path:last-of-type:not(:first-of-type)) {
  animation-delay: 0.75s;
}

/* Eight sparks that burst from the check once it is drawn. */
.result-spark {
  position: absolute;
  left: 50%;
  top: 50%;
  width: 6px;
  height: 6px;
  margin: -3px;
  border-radius: 50%;
  background: currentColor;
  opacity: 0;
  animation: result-spark 0.7s ease-out 0.95s both;
}

.spark-1 { --spark-x: 0px; --spark-y: -64px; }
.spark-2 { --spark-x: 45px; --spark-y: -45px; background: var(--rd-grad-from); }
.spark-3 { --spark-x: 64px; --spark-y: 0px; }
.spark-4 { --spark-x: 45px; --spark-y: 45px; background: var(--rd-grad-to); }
.spark-5 { --spark-x: 0px; --spark-y: 64px; }
.spark-6 { --spark-x: -45px; --spark-y: 45px; background: var(--rd-grad-from); }
.spark-7 { --spark-x: -64px; --spark-y: 0px; }
.spark-8 { --spark-x: -45px; --spark-y: -45px; background: var(--rd-grad-to); }

@keyframes result-draw {
  to { stroke-dashoffset: 0; }
}

@keyframes result-pop {
  0% { transform: scale(1); }
  40% { transform: scale(1.12); }
  100% { transform: scale(1); }
}

@keyframes result-shake {
  0%, 100% { transform: translateX(0); }
  20%, 60% { transform: translateX(-6px); }
  40%, 80% { transform: translateX(6px); }
}

@keyframes result-spark {
  0% { opacity: 1; transform: translate(0, 0) scale(1); }
  100% { opacity: 0; transform: translate(var(--spark-x), var(--spark-y)) scale(0.3); }
}

@media (prefers-reduced-motion: reduce) {
  .result-mark,
  .result-icon :deep(circle),
  .result-icon :deep(path),
  .result-spark {
    animation: none;
  }

  .result-icon :deep(circle),
  .result-icon :deep(path) {
    stroke-dashoffset: 0;
  }
}
</style>
