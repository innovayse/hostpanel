<template>
  <!-- The marks sit on a light panel with clear space around each, as the schemes' artwork rules ask, on any page colour. -->
  <ul
    v-if="shown.length"
    ref="list"
    class="flex flex-wrap items-center gap-2 rounded-[var(--rd-r)] bg-on-brand px-3 py-2"
    :aria-label="$t('legal.paymentMarks')"
    :data-testid="testid"
  >
    <li v-for="mark in shown" :key="mark" class="flex h-7 items-center px-1">
      <img
        :src="paymentCardMarkSrc(mark)"
        :alt="PAYMENT_CARD_MARK_LABELS[mark]"
        class="h-6 w-auto"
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
import { computed, onMounted, ref, useTemplateRef } from 'vue'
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

// The server sends the images in the page, so one can fail before hydration attaches the error listener and its
// event is lost. An image already settled at mount is decoded, which rejects exactly when it did not load.
onMounted(() => {
  for (const image of list.value?.querySelectorAll('img') ?? []) {
    if (image.complete) {
      image.decode().catch(() => hide(image.dataset.mark as PaymentCardMark))
    }
  }
})
</script>
