<template>
  <UiCard tone="bare" padding="lg" class="rd-card relative overflow-hidden" data-testid="kb-helpful">
    <UiDecor class="-right-16 -top-16 h-40 w-40 rounded-full bg-primary-500/10 blur-3xl" />
    <Transition mode="out-in" enter-active-class="rd-pop" leave-active-class="transition-opacity duration-150" leave-to-class="opacity-0">
      <UiStack v-if="!modelValue" key="ask" direction="row" wrap justify="between" align="center" gap="md" class="relative">
        <UiStack gap="none">
          <UiText weight="semibold">{{ t('kb.helpful') }}</UiText>
          <UiText size="sm" tone="subtle">{{ t('rdSupport.article.helpfulHint') }}</UiText>
        </UiStack>
        <UiStack direction="row" gap="xs">
          <UiButton variant="subtle" pill data-testid="kb-vote-yes" @click="emit('update:modelValue', KbVote.Yes)">
            <ThumbsUp :size="16" :stroke-width="2" class="mr-2" />
            {{ t('kb.yes') }}
          </UiButton>
          <UiButton variant="ghost" pill class="border border-border" data-testid="kb-vote-no" @click="emit('update:modelValue', KbVote.No)">
            <ThumbsDown :size="16" :stroke-width="2" class="mr-2" />
            {{ t('kb.no') }}
          </UiButton>
        </UiStack>
      </UiStack>

      <UiStack v-else key="thanks" direction="row" wrap align="center" gap="md" class="relative" data-testid="kb-helpful-thanks">
        <UiTile :icon="modelValue === KbVote.Yes ? PartyPopper : LifeBuoy" size="lg" :tone="modelValue === KbVote.Yes ? UiTone.Success : UiTone.Info" />
        <UiStack gap="none" class="min-w-0 flex-1">
          <UiText weight="semibold">{{ modelValue === KbVote.Yes ? t('rdSupport.article.thanksYes') : t('rdSupport.article.thanksNo') }}</UiText>
          <UiText size="sm" tone="subtle">{{ modelValue === KbVote.Yes ? t('rdSupport.article.thanksYesHint') : t('rdSupport.article.thanksNoHint') }}</UiText>
        </UiStack>
        <UiButton v-if="modelValue === KbVote.No" :to="localePath(SITE_CONTACT_PATH)" variant="primary" size="sm" data-testid="kb-helpful-contact">
          <MessageSquare :size="14" :stroke-width="2" class="mr-1.5" />
          {{ t('common.contactUs') }}
        </UiButton>
        <UiButton variant="ghost" size="sm" data-testid="kb-helpful-undo" @click="emit('update:modelValue', null)">
          <Undo2 :size="14" :stroke-width="2" class="mr-1.5" />
          {{ t('rdSupport.article.changeVote') }}
        </UiButton>
      </UiStack>
    </Transition>
  </UiCard>
</template>

<script setup lang="ts">
/**
 * KbHelpfulVote: the "was this article helpful?" card at the end of an article. Two pill buttons; a choice swaps the
 * question for a thank-you (with the way to the contact page after a "no") and can be taken back. The vote stays on
 * the page only, as before: nothing is sent.
 */
import { LifeBuoy, MessageSquare, PartyPopper, ThumbsDown, ThumbsUp, Undo2 } from 'lucide-vue-next'
import { SITE_CONTACT_PATH } from '~/constants/siteRoutes'
import { KbVote } from '~/types/kbvote'
import { UiTone } from '~/utils/ui/enums'

/** Props of KbHelpfulVote. */
interface Props {
  /** The reader's vote (v-model), or null before one. */
  modelValue: KbVote | null
}

defineProps<Props>()

/** Events of KbHelpfulVote. */
const emit = defineEmits<{
  /** The vote changed. */
  'update:modelValue': [value: KbVote | null]
}>()

/** Translates a key in the active language. */
const { t } = useI18n()

/** Localised path builder from the i18n module. */
const localePath = useLocalePath()
</script>
