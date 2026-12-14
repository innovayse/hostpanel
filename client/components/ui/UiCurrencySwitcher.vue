<template>
  <!-- Nothing to offer: no currencies loaded yet, or a guest with a single enabled currency. -->
  <div v-if="visible" ref="wrapperRef" class="relative" data-testid="currency-switcher">
    <!-- A signed-in client's currency is fixed on their record: shown read-only with a hint. -->
    <UiTooltip v-if="isFixed">
      <button
        type="button"
        data-testid="currency-switcher-fixed"
        :aria-label="$t('ui.currencyFixed')"
        :title="$t('ui.currencyFixed')"
        :class="triggerClasses"
      >
        <span class="text-sm font-medium text-rd-text" data-testid="currency-switcher-current">{{ currentCode }}</span>
        <Lock :size="12" :stroke-width="2" class="text-rd-faint" />
      </button>
      <template #content>
        <span data-testid="currency-switcher-hint">{{ $t('ui.currencyFixed') }}</span>
      </template>
    </UiTooltip>

    <!-- A guest picks from the enabled billing currencies. -->
    <template v-else>
      <button
        type="button"
        data-testid="currency-switcher-trigger"
        :aria-label="$t('ui.currency')"
        :aria-expanded="isOpen"
        :class="triggerClasses"
        @click="isOpen = !isOpen"
      >
        <span class="text-sm font-medium text-rd-text" data-testid="currency-switcher-current">{{ currentCode }}</span>
        <ChevronDown :size="14" :stroke-width="2" class="text-rd-faint transition-transform duration-200" :class="isOpen ? 'rotate-180' : ''" />
      </button>

      <UiSheetPanel
        :open="isOpen"
        :anchored-class="menuClasses"
        :transition="MENU_TRANSITION"
        role="menu"
        @close="isOpen = false"
      >
        <button
          v-for="option in options"
          :key="option.code"
          type="button"
          role="menuitem"
          :data-testid="`currency-option-${option.code}`"
          class="w-full flex min-h-11 items-center gap-3 px-4 py-2.5 text-sm transition-colors duration-150 focus:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-rd-accent/40"
          :class="option.code === currentCode
            ? 'bg-rd-accent-soft text-rd-accent font-medium'
            : 'text-rd-muted hover:bg-rd-surface-2 hover:text-rd-text'"
          @click="choose(option.code)"
        >
          <span class="flex-1 text-left">{{ option.code }}</span>
          <span class="text-rd-faint">{{ option.symbol }}</span>
          <Check v-if="option.code === currentCode" :size="14" :stroke-width="2.5" class="text-rd-accent flex-shrink-0" />
        </button>
      </UiSheetPanel>
    </template>
  </div>
</template>

<script setup lang="ts">
/**
 * CurrencySwitcher (`UiCurrencySwitcher`): the site-wide billing-currency picker.
 *
 * Reads the enabled billing currencies from the currency store (`public/billing-currencies`) and
 * writes the choice back through it, so the selection persists in the store's own localStorage key
 * and every page that watches the payer's currency (home, hosting, products, domains) reads its
 * prices again in the new one. A signed-in client whose currency is fixed on their record gets the
 * same chip read-only, with a hint explaining why: the backend prices them in that currency
 * whatever is requested.
 */
import { computed, onMounted, ref } from 'vue'
import { Check, ChevronDown, Lock } from 'lucide-vue-next'
import { onClickOutside } from '@vueuse/core'
import { useCurrencyStore } from '~/stores/currency'
import { UiMenuAlign, UiPlacement } from '~/utils/ui/enums'
import { menuAlignClasses } from '~/utils/ui/menuAlign'
import { FOCUS_RING, PICKER_TRIGGER } from '~/utils/ui/tones'

/** Pop of the menu next to the chip from `sm` up (a phone gets the bottom sheet's slide). */
const MENU_TRANSITION = {
  enterActiveClass: 'transition duration-150 ease-out',
  enterFromClass: 'opacity-0 scale-95',
  leaveActiveClass: 'transition duration-100 ease-in',
  leaveToClass: 'opacity-0 scale-95',
}

/** Props of CurrencySwitcher. */
interface Props {
  /** Whether the menu opens below or above the trigger. */
  placement?: `${UiPlacement}`
  /** Edge of the trigger the menu lines up with: `end` (default) for the right end of a header. */
  align?: `${UiMenuAlign}`
  /** Replaces the default tinted frame of the trigger (shape, spacing and colours); focus and display stay. */
  triggerClass?: string
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  placement: UiPlacement.Bottom,
  align: UiMenuAlign.End,
  triggerClass: undefined,
})

/** The currency store: enabled currencies, the payer's currency and the guest's selection. */
const currencyStore = useCurrencyStore()

/** Whether the menu is showing. */
const isOpen = ref(false)

/** The root element, used to detect outside clicks. */
const wrapperRef = ref<HTMLElement | null>(null)

// A click inside the phone bottom sheet (moved to <body>) is not outside the switcher.
onClickOutside(wrapperRef, () => {
  isOpen.value = false
}, { ignore: ['[data-ui-sheet]'] })

// The selection lives in localStorage, which only the browser can read, so restore and load on mount.
onMounted(() => {
  currencyStore.init()
  void currencyStore.load()
})

/** True when the signed-in client's currency is fixed and the chip is read-only. */
const isFixed = computed(() => currencyStore.isFixed)

/** The code the visitor is priced in, empty before it resolves. */
const currentCode = computed(() => currencyStore.payerCode ?? '')

/** The currencies offered, each with the symbol printed next to its code. */
const options = computed(() =>
  currencyStore.currencies.map(currency => ({
    code: currency.code,
    symbol: (currency.prefix || currency.suffix).trim(),
  })),
)

/** Whether anything is shown: a fixed client's currency, or a guest with a real choice. */
const visible = computed(() => {
  if (!currentCode.value) {
    return false
  }
  return isFixed.value || options.value.length > 1
})

/** Class list of the trigger chip. */
const triggerClasses = computed(() => [
  'flex',
  props.triggerClass ?? `min-h-11 items-center gap-2 px-3 py-2 sm:min-h-0 rounded-[var(--rd-r)] ${PICKER_TRIGGER}`,
  FOCUS_RING,
].join(' '))

/** Class list of the menu panel. */
const menuClasses = computed(() => [
  menuAlignClasses(props.align),
  'w-36 rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface shadow-[var(--rd-shadow-3)] overflow-hidden py-1 z-50',
  props.placement === UiPlacement.Top ? 'bottom-full mb-2' : 'top-full mt-2',
].join(' '))

/**
 * Chooses a currency for the guest and closes the menu.
 *
 * @param code ISO 4217 code of the chosen currency.
 */
const choose = (code: string): void => {
  currencyStore.select(code)
  isOpen.value = false
}
</script>
