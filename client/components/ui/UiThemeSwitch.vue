<template>
  <!--
    Rendered only while the operator allows visitors to switch, like UiThemeToggle: the composable's toggle() is a no-op
    otherwise, so this is the visible half of one rule.

    Which side the knob sits on and which body it carries follow `<html class="dark">` in CSS, never `isDark`: under the
    `system` default the server renders as dark, and production Vue does not patch markup that disagrees after
    hydration, so a state class taken from the composable would leave a light-device visitor looking at the moon.
    `aria-checked` and the title are set once the mode is certain, for the same reason.
  -->
  <button
    v-if="userToggleEnabled"
    type="button"
    role="switch"
    class="theme-switch"
    :aria-checked="checked"
    :aria-label="title ?? $t('ui.theme.switchDark')"
    :title="title"
    :data-testid="testid"
    @click="toggle"
  >
    <span class="theme-sky" aria-hidden="true">
      <span class="theme-star theme-star-1" />
      <span class="theme-star theme-star-2" />
      <span class="theme-star theme-star-3" />
      <span class="theme-cloud" />
    </span>
    <span class="theme-knob" aria-hidden="true">
      <Sun :size="15" :stroke-width="2" class="theme-icon theme-sun" />
      <Moon :size="14" :stroke-width="2" class="theme-icon theme-moon" />
    </span>
  </button>
</template>

<script setup lang="ts">
/**
 * ThemeSwitch (`UiThemeSwitch`): the light / dark switch drawn as a small sky. By day a warm sky with a cloud and a white
 * knob carrying the sun on the right; at night a deep sky with twinkling stars and a pale knob carrying the moon on the
 * left. The knob springs across. The same control as the Innovayse portal's theme switch, painted from the theme tokens
 * (`--theme-switch-*` in `assets/css/ui.css`), so the screen carries no colour of its own.
 *
 * Hidden when `portal.theme.user_toggle` is `false`, exactly like UiThemeToggle.
 */
import { computed, onMounted, ref } from 'vue'
import { Moon, Sun } from 'lucide-vue-next'

/** Props of ThemeSwitch. */
interface Props {
  /** `data-testid` of the switch. */
  testid?: string
}

withDefaults(defineProps<Props>(), {
  testid: 'theme-toggle',
})

/** Translator for the strings this component builds itself. */
const { t } = useI18n()
/** Current color mode, whether visitors may switch it, and the switch action. */
const { isDark, applied, userToggleEnabled, toggle } = useAppColorMode()

/** False until the browser knows the mode; the server may not (see the template note). */
const mounted = ref(false)
onMounted(() => {
  mounted.value = true
})

/** Whether the mode is certain: after mount, or from the first render when the server already knew it. */
const known = computed(() => mounted.value || applied.value !== null)

/** The switch's state for assistive technology: on while the dark theme is on; unset until the mode is certain. */
const checked = computed(() => (known.value ? isDark.value : undefined))

/** Tooltip and accessible name, saying what a click does, only once the mode is certain. */
const title = computed(() => (known.value ? (isDark.value ? t('ui.theme.switchLight') : t('ui.theme.switchDark')) : undefined))
</script>

<style scoped>
.theme-switch {
  position: relative;
  display: inline-flex;
  flex: none;
  align-items: center;
  width: 4rem;
  height: 2.25rem;
  padding: 0.25rem;
  border-radius: var(--radius-pill);
  outline: none;
  cursor: pointer;
  background: var(--theme-switch-day);
  box-shadow: var(--theme-switch-inset-day);
  transition: background var(--duration-slow) ease, box-shadow var(--duration-base) ease;
}
.theme-switch:hover { box-shadow: var(--theme-switch-inset-day), var(--theme-switch-ring); }
.theme-switch:focus-visible { box-shadow: var(--theme-switch-focus); }
:global(.dark .theme-switch) { background: var(--theme-switch-night); box-shadow: var(--theme-switch-inset-night); }
:global(.dark .theme-switch:hover) { box-shadow: var(--theme-switch-inset-night), var(--theme-switch-ring); }
:global(.dark .theme-switch:focus-visible) { box-shadow: var(--theme-switch-focus); }

/* The sky's decorations sit on the half the knob leaves free: the left half by day, the right half at night. Only
   transform and opacity change, so every move animates. */
.theme-sky { position: absolute; inset: 0; overflow: hidden; border-radius: inherit; pointer-events: none; }
.theme-star {
  position: absolute;
  width: 3px;
  height: 3px;
  border-radius: var(--radius-pill);
  background: var(--theme-switch-star);
  opacity: 0;
  transform: translateY(4px);
  transition: opacity var(--duration-base) ease, transform var(--duration-slow) ease;
}
.theme-star-1 { left: 40px; top: 9px; }
.theme-star-2 { left: 50px; top: 21px; width: 2px; height: 2px; }
.theme-star-3 { left: 54px; top: 10px; width: 2px; height: 2px; }
:global(.dark .theme-star) { opacity: 0.9; transform: none; animation: theme-twinkle 2.6s ease-in-out infinite; }
:global(.dark .theme-star-2) { animation-delay: 0.8s; }
:global(.dark .theme-star-3) { animation-delay: 1.6s; }
.theme-cloud {
  position: absolute;
  left: 10px;
  top: 13px;
  width: 16px;
  height: 7px;
  border-radius: var(--radius-pill);
  background: var(--theme-switch-cloud);
  box-shadow: -5px -3px 0 1px var(--theme-switch-cloud);
  opacity: 1;
  transition: opacity var(--duration-base) ease, transform var(--duration-slow) ease;
}
:global(.dark .theme-cloud) { opacity: 0.35; transform: translateX(22px) translateY(3px) scale(0.7); }

/* The knob carries the current body and springs to its side. */
.theme-knob {
  position: relative;
  z-index: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  width: 1.75rem;
  height: 1.75rem;
  border-radius: var(--radius-pill);
  background: var(--theme-switch-knob-day);
  box-shadow: var(--theme-switch-glow-day);
  transform: translateX(1.75rem);
  transition: transform var(--duration-slow) var(--ease-spring), background var(--duration-base) ease, box-shadow var(--duration-base) ease;
}
:global(.dark .theme-knob) { background: var(--theme-switch-knob-night); box-shadow: var(--theme-switch-glow-night); transform: translateX(0); }
.theme-icon { position: absolute; transition: opacity var(--duration-base) ease, transform var(--duration-slow) var(--ease-spring); }
.theme-sun { color: var(--theme-switch-sun); }
.theme-moon { color: var(--theme-switch-moon); opacity: 0; transform: rotate(-90deg) scale(0.4); }
:global(.dark .theme-sun) { opacity: 0; transform: rotate(-90deg) scale(0.4); }
:global(.dark .theme-moon) { opacity: 1; transform: none; }
.theme-switch:hover .theme-sun { transform: rotate(45deg); }
:global(.dark .theme-switch:hover .theme-sun) { transform: rotate(-90deg) scale(0.4); }

@keyframes theme-twinkle { 50% { opacity: 0.3; } }

/* The durations are tokens that reduced motion already shortens; the endless twinkle is stopped here. */
@media (prefers-reduced-motion: reduce) {
  :global(.dark .theme-star) { animation: none; }
}
</style>
