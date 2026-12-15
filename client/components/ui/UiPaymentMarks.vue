<template>
  <!-- The panel follows the theme: light on a light page, the page's own colour with a hairline on a dark one, where
       a mark with a dark image swaps to it and a mark without one keeps a light ground. CSS picks the image, so the
       server-rendered page is right before any script runs. Each mark is fitted into the same box: at one height a
       wide wordmark would be more than twice the size of a compact symbol. -->
  <ul
    v-if="shown.length"
    ref="list"
    class="flex flex-wrap items-center gap-2 rounded-[var(--rd-r)] border border-transparent bg-on-brand px-3 py-2 dark:border-rd-line dark:bg-transparent"
    :aria-label="$t('legal.paymentMarks')"
    :data-testid="testid"
  >
    <li
      v-for="mark in shown"
      :key="mark"
      class="flex items-center px-1"
      :class="{ 'dark:rounded dark:bg-on-brand dark:py-0.5': onDark(mark) === PaymentCardMarkOnDark.LightGround }"
    >
      <img
        :src="paymentCardMarkSrc(mark)"
        :alt="PAYMENT_CARD_MARK_LABELS[mark]"
        class="h-5 w-12 object-contain"
        :class="{ 'dark:hidden': onDark(mark) === PaymentCardMarkOnDark.OwnImage }"
        loading="lazy"
        :data-mark="mark"
        :data-testid="`${testid}-${mark}`"
        @error="hide(mark)"
      >
      <img
        v-if="onDark(mark) === PaymentCardMarkOnDark.OwnImage"
        :src="paymentCardMarkDarkSrc(mark)"
        :alt="PAYMENT_CARD_MARK_LABELS[mark]"
        class="hidden h-5 w-12 object-contain dark:block"
        loading="lazy"
        :data-mark="mark"
        :data-testid="`${testid}-${mark}-dark`"
        @error="hide(mark)"
      >
    </li>
  </ul>
</template>

<script setup lang="ts">
/**
 * UiPaymentMarks: the card scheme marks an operator accepts (`portal.payments.card_marks`), shown in the
 * footer and beside the checkout pay button. A mark whose image the install does not carry is dropped
 * instead of showing a broken image; with no mark left the list renders nothing.
 */
import {
  PAYMENT_CARD_MARK_LABELS,
  PaymentCardMarkOnDark,
  paymentCardMarkDarkSrc,
  paymentCardMarkOnDark as onDark,
  paymentCardMarkSrc,
  type PaymentCardMark,
} from '~/constants/paymentCardMarks'
import { computed, ref, useTemplateRef } from 'vue'
import { useFailedImages } from '~/composables/useFailedImages'
import { useLegalIdentity } from '~/composables/useLegalIdentity'

/** Props of UiPaymentMarks. */
interface Props {
  /** `data-testid` of the list; each mark adds `-<name>`. */
  testid?: string
}

withDefaults(defineProps<Props>(), { testid: 'payment-marks' })

/** The operator's accepted card schemes. */
const { cardMarks } = useLegalIdentity()

/** Marks whose image failed to load in this page. */
const missing = ref<PaymentCardMark[]>([])

/** The marks to draw: accepted ones whose image loads. */
const shown = computed(() => cardMarks.value.filter(mark => !missing.value.includes(mark)))

/**
 * Drops a mark whose image is not served.
 *
 * @param mark - The mark whose image failed.
 */
const hide = (mark: PaymentCardMark): void => {
  if (!missing.value.includes(mark)) {
    missing.value = [...missing.value, mark]
  }
}

/** The rendered list; null while no mark is shown. */
const list = useTemplateRef<HTMLUListElement>('list')

// A mark that failed before hydration never reaches the `error` listener.
useFailedImages(list, image => hide(image.dataset.mark as PaymentCardMark))
</script>
