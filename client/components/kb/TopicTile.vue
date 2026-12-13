<template>
  <UiTile :icon="resolved" :size="size" :class="TILE_CLASSES" />
</template>

<script setup lang="ts">
/**
 * KbTopicTile: the gradient icon tile of a support topic (a knowledgebase category, an FAQ topic).
 *
 * The icon is the one given, or one picked from the topic's name (domains get a globe, billing a card, and so on, in
 * the languages the portal ships); a name no rule knows still gets a stable icon of its own, so a grid of topics never
 * shows the same picture twice in a row by accident.
 */
import type { Component } from 'vue'
import { BookOpen, Compass, CreditCard, Globe, Layers, LayoutTemplate, Lightbulb, Mail, Rocket, Server, ShieldCheck, UserRound } from 'lucide-vue-next'
import { UiTileSize } from '~/utils/ui/enums'

/** Props of KbTopicTile. */
interface Props {
  /** The topic's name, read to pick an icon. */
  name?: string
  /** An explicit icon; wins over the name. */
  icon?: Component
  /** Tile size. */
  size?: `${UiTileSize}`
}

/** Props of the component with their defaults applied. */
const props = withDefaults(defineProps<Props>(), {
  name: '',
  icon: undefined,
  size: UiTileSize.Xl,
})

/** One rule: name fragments (lower case) and the icon they stand for. */
interface IconRule {
  /** Fragments of a topic name, in any shipped language. */
  words: readonly string[]
  /** The icon shown for a match. */
  icon: Component
}

/** The rules, first match wins. */
const RULES: readonly IconRule[] = [
  { words: ['domain', 'dns', 'домен', 'դոմեն', 'dominio'], icon: Globe },
  { words: ['mail', 'почт', 'փոստ', 'correo', 'courriel'], icon: Mail },
  { words: ['host', 'server', 'vps', 'хостинг', 'сервер', 'հոսթ', 'սերվեր', 'serveur', 'servidor'], icon: Server },
  { words: ['bill', 'invoice', 'pay', 'счет', 'счёт', 'оплат', 'վճար', 'rechnung', 'factur', 'pago', 'paiement'], icon: CreditCard },
  { words: ['ssl', 'secur', 'безопас', 'защит', 'անվտանգ', 'sicher', 'segur', 'sécur'], icon: ShieldCheck },
  { words: ['account', 'аккаунт', 'профил', 'հաշիվ', 'konto', 'cuenta', 'compte'], icon: UserRound },
  { words: ['start', 'begin', 'начал', 'սկս', 'démarr', 'empez'], icon: Rocket },
  { words: ['wordpress', 'cms', 'site', 'сайт', 'կայք', 'web'], icon: LayoutTemplate },
]

/** Icons for a name no rule matches, picked by a stable hash of the name. */
const FALLBACKS: readonly Component[] = [BookOpen, Lightbulb, Layers, Compass]

/** The gradient fill of the tile and its lift on a hovered card. */
const TILE_CLASSES = 'bg-gradient-brand text-on-brand shadow-glow-primary transition-transform duration-300 group-hover:-rotate-3 group-hover:scale-110 motion-reduce:transition-none'

/** The icon drawn: the explicit one, a matching rule's, or a stable fallback. */
const resolved = computed<Component>(() => {
  if (props.icon) {
    return props.icon
  }
  const name = props.name.toLowerCase()
  const rule = RULES.find(entry => entry.words.some(word => name.includes(word)))
  if (rule) {
    return rule.icon
  }
  const hash = [...name].reduce((sum, char) => sum + char.charCodeAt(0), 0)
  return FALLBACKS[hash % FALLBACKS.length] ?? BookOpen
})
</script>
