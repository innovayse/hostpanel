<template>
  <UiStack
    gap="none"
    class="rd-page relative min-h-dvh overflow-hidden"
    data-testid="auth-shell"
  >
    <UiBackdrop variant="aurora" class="opacity-60" />

    <!-- Demo notice: auth pages use no layout, so the shell carries the banner itself, in a row of its own above both sides. -->
    <LayoutDemoBanner class="relative z-20 shrink-0" />

    <UiStack direction="row" align="stretch" gap="none" class="flex-1" data-testid="auth-shell-sides">
      <!-- Brand side (wide screens): the promise of the client area over the deep brand panel. -->
      <UiStack gap="none" justify="between" class="rd-promo relative z-10 m-4 hidden overflow-hidden !rounded-3xl p-10 lg:flex lg:w-5/12 xl:p-14" data-testid="auth-shell-brand">
        <UiDecor class="rd-float -right-16 top-24 h-56 w-56 rounded-full rd-glow-light blur-2xl" />
        <UiStack :as="UiStackTag.Span" direction="row" align="center" gap="xs" class="rd-eyebrow !text-on-brand/70">
          <UiBlock as="span" class="rd-live-dot text-on-brand" aria-hidden="true" />
          {{ $t('rdShell.auth.eyebrow') }}
        </UiStack>

        <UiStack gap="none" class="relative">
          <UiHeading :level="2" size="bare" class="font-display text-4xl font-bold leading-[1.1] tracking-tight text-on-brand xl:text-5xl">
            {{ $t('rdShell.auth.headline') }}
            <UiBlock as="span" class="block text-on-brand/70">{{ $t('rdShell.auth.headlineAccent') }}</UiBlock>
          </UiHeading>
          <UiText size="lg" tone="inherit" class="mt-5 text-on-brand/75">{{ $t('rdShell.auth.lead') }}</UiText>

          <UiStack gap="sm" class="mt-10">
            <UiStack
              v-for="(point, index) in points"
              :key="point.key"
              direction="row"
              align="center"
              gap="sm"
              class="rd-glass-card rounded-2xl !border-on-brand/15 !bg-on-brand/10 px-4 py-3 animate-reveal-up motion-reduce:animate-none"
              :class="revealDelay(200 + index * 120)"
            >
              <UiStack :as="UiStackTag.Span" direction="row" align="center" justify="center" gap="none" class="h-9 w-9 shrink-0 rounded-xl bg-on-brand/15">
                <component :is="point.icon" :size="18" :stroke-width="2" class="text-on-brand" />
              </UiStack>
              <UiText size="sm" weight="medium" tone="inherit" class="text-on-brand">{{ $t(`rdShell.auth.${point.key}`) }}</UiText>
            </UiStack>
          </UiStack>
        </UiStack>

        <UiStack :as="UiStackTag.Span" direction="row" align="center" gap="xs" class="text-xs text-on-brand/60">
          <Lock :size="13" :stroke-width="2" />
          {{ $t('rdShell.auth.secure') }}
        </UiStack>
      </UiStack>

      <!-- Form side -->
      <UiStack direction="row" align="center" justify="center" gap="none" class="relative z-10 flex-1 px-4 pb-8 pt-12 max-sm:items-start sm:py-16">
        <!-- Auth card width: an intrinsically small card, not page layout. -->
        <UiStack gap="none" class="w-full max-w-md">
          <UiStack align="center" gap="none" class="rd-rise mb-6 sm:mb-8 text-center">
            <ClientAuthLogo v-if="showLogo" />
            <UiHeading v-if="title" :level="1" size="bare" class="font-display text-xl font-bold break-words sm:text-3xl tracking-tight text-rd-text" data-testid="auth-shell-title">{{ title }}</UiHeading>
            <UiText v-if="subtitle" tone="inherit" size="sm" class="mt-2 text-rd-muted" data-testid="auth-shell-subtitle">{{ subtitle }}</UiText>
          </UiStack>

          <UiCard tone="bare" padding="xl" class="rd-card rd-gradient-border rd-rise shadow-[var(--rd-shadow-3)] [animation-delay:80ms]">
            <slot />
          </UiCard>

          <UiStack v-if="$slots.footer" align="center" gap="none" class="rd-rise mt-6 text-center text-rd-muted [animation-delay:160ms]">
            <slot name="footer" />
          </UiStack>
        </UiStack>
      </UiStack>
    </UiStack>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * The page frame every signed-out client page shares (sign-in, registration, password reset, confirmations,
 * invitation, unsubscribe): on wide screens a deep brand panel with the promise of the client area and three
 * glass points beside the form; on every screen the logo, a title and subtitle and the form card with the brand
 * gradient hairline, all rising in on draw over the soft aurora backdrop. The notice of a demo stands above both sides.
 *
 * One frame means one place to restyle every signed-out page and one light/dark behaviour.
 */
import { Headphones, Lock, ReceiptText, Server } from 'lucide-vue-next'
import { revealDelay } from '~/utils/reveal'
import { UiStackTag } from '~/utils/ui/enums'

/** Props of ClientAuthShell. */
interface Props {
  /** Heading above the card; omitted by pages whose card carries the whole message. */
  title?: string
  /** Line under the heading. */
  subtitle?: string
  /** Whether the logo is shown above the heading. */
  showLogo?: boolean
}

withDefaults(defineProps<Props>(), {
  title: undefined,
  subtitle: undefined,
  showLogo: true
})

/** The three points of the brand panel, each reading `rdShell.auth.<key>`. */
const points = [
  { key: 'pointServices', icon: Server },
  { key: 'pointBilling', icon: ReceiptText },
  { key: 'pointSupport', icon: Headphones },
] as const
</script>
