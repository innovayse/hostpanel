<template>
  <!-- The marks sit on a light panel with clear space around each, as the schemes' artwork rules ask, on any page colour.
       Each is fitted into the same box: at one height a wide wordmark would be more than twice the size of a compact symbol. -->
  <ul
    v-if="shown.length"
    ref="list"
    class="flex flex-wrap items-center gap-2 rounded-[var(--rd-r)] bg-on-brand px-3 py-2"
    :aria-label="$t('legal.paymentMarks')"
    :data-testid="testid"
  >
    <li v-for="mark in shown" :key="mark" class="flex items-center px-1">
      <img
        :src="paymentCardMarkSrc(mark)"
        :alt="PAYMENT_CARD_MARK_LABELS[mark]"
        class="h-5 w-12 object-contain"
        loading="lazy"
        :data-mark="mark"
        :data-testid="`${testid}-${mark}`"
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
import { PAYMENT_CARD_MARK_LABELS, paymentCardMarkSrc, type PaymentCardMark } from '~/constants/paymentCardMarks'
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
