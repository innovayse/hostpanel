<template>
  <Teleport to="body">
    <Transition
      enter-active-class="transition duration-200 ease-out"
      leave-active-class="transition duration-150 ease-in"
      enter-from-class="opacity-0"
      leave-to-class="opacity-0"
    >
      <div v-if="modelValue" class="fixed inset-0 z-50 flex items-start justify-center p-4 pt-[12vh]" :data-testid="testid">
        <div class="absolute inset-0 bg-overlay-backdrop backdrop-blur-sm" aria-hidden="true" @click="close" />
        <div
          ref="panel"
          role="dialog"
          aria-modal="true"
          :aria-label="title"
          class="rd-pop relative flex max-h-[70vh] w-full max-w-xl flex-col overflow-hidden rounded-[var(--rd-r-lg)] border border-rd-line bg-rd-surface shadow-[var(--rd-shadow-3)]"
        >
          <div class="flex items-center gap-3 border-b border-rd-line px-4">
            <Search :size="18" :stroke-width="1.9" class="shrink-0 text-rd-faint" aria-hidden="true" />
            <input
              ref="input"
              v-model="query"
              type="text"
              role="combobox"
              aria-expanded="true"
              :aria-controls="listId"
              :aria-activedescendant="activeId"
              :placeholder="placeholder"
              class="h-14 min-w-0 flex-1 bg-transparent text-base sm:text-[15px] text-rd-text outline-none placeholder:text-rd-faint"
              :data-testid="`${testid}-input`"
              @keydown.down.prevent="move(1)"
              @keydown.up.prevent="move(-1)"
              @keydown.enter.prevent="choose(results[cursor])"
            >
            <kbd class="rd-kbd">Esc</kbd>
          </div>

          <ul :id="listId" role="listbox" class="min-h-0 flex-1 overflow-y-auto p-2">
            <template v-for="section in sections" :key="section.key">
              <li class="px-3 pb-1 pt-2 text-xs font-semibold uppercase tracking-normal sm:tracking-[0.07em] text-rd-faint" role="presentation">
                {{ section.title }}
              </li>
              <li
                v-for="entry in section.entries"
                :id="`${listId}-${entry.index}`"
                :key="entry.command.key"
                role="option"
                :aria-selected="entry.index === cursor"
                class="flex min-h-11 cursor-pointer items-center gap-3 rounded-[var(--rd-r)] px-3 py-2.5 text-sm transition-colors duration-150"
                :class="entry.index === cursor ? 'bg-rd-accent-soft text-rd-accent-ink' : 'text-rd-text'"
                :data-testid="`${testid}-${entry.command.key}`"
                @mousemove="cursor = entry.index"
                @click="choose(entry.command)"
              >
                <span class="grid h-8 w-8 shrink-0 place-items-center rounded-[var(--rd-r-sm)] bg-rd-surface-2" aria-hidden="true">
                  <component :is="entry.command.icon" :size="16" :stroke-width="1.9" />
                </span>
                <span class="min-w-0 flex-1 truncate font-medium">{{ entry.command.label }}</span>
                <CornerDownLeft v-if="entry.index === cursor" :size="14" :stroke-width="2" class="shrink-0 opacity-70" aria-hidden="true" />
              </li>
            </template>
            <li v-if="!results.length" class="px-3 py-10 text-center text-sm text-rd-muted" role="presentation" :data-testid="`${testid}-empty`">
              {{ emptyText(query) }}
            </li>
          </ul>

          <p v-if="hint" class="border-t border-rd-line px-4 py-2.5 text-xs text-rd-faint">{{ hint }}</p>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script lang="ts">
import type { Component } from 'vue'
import { computed, nextTick, ref, useId, watch } from 'vue'
import { CornerDownLeft, Search } from 'lucide-vue-next'
import { useOverlay } from '~/utils/ui/overlay'

/** One entry of a command palette. */
export interface UiCommand {
  /** Stable key, also the test id suffix. */
  key: string
  /** What the entry says; the search matches it. */
  label: string
  /** Lucide icon of the entry. */
  icon: Component
  /** The group the entry is listed under. */
  group: string
}

/** A titled group of entries. */
export interface UiCommandGroup {
  /** Key matching {@link UiCommand.group}. */
  key: string
  /** Heading of the group. */
  title: string
}
</script>

<script setup lang="ts">
/**
 * UiCommandPalette: a centred search dialog (⌘K) that filters a list of commands as the reader types, grouped under
 * headings, moved through with the arrow keys and chosen with Enter or a click. Closes on Escape and a backdrop click,
 * traps focus and locks the page scroll while open. Emits `select` with the chosen command; the caller acts on it.
 */

/** An entry with its place in the flat list the cursor moves through. */
interface IndexedCommand {
  /** The entry. */
  command: UiCommand
  /** Its position among all shown entries. */
  index: number
}

/** Props of UiCommandPalette. */
interface Props {
  /** Whether the palette is open (v-model). */
  modelValue: boolean
  /** Every command, in display order. */
  commands: UiCommand[]
  /** The groups, in display order; a group without matches is left out. */
  groups: UiCommandGroup[]
  /** Accessible name of the dialog. */
  title: string
  /** Grey hint inside the field. */
  placeholder?: string
  /** Footer line with the keys. */
  hint?: string
  /** Builds the line shown when nothing matches, from the typed text. */
  emptyText?: (query: string) => string
  /** `data-testid` of the dialog; inner parts are suffixed. */
  testid?: string
}

/** Props of the palette. */
const props = withDefaults(defineProps<Props>(), {
  placeholder: '',
  hint: '',
  emptyText: () => '',
  testid: 'ui-command-palette',
})

/** Events of UiCommandPalette. */
const emit = defineEmits<{
  /** Opens or closes the palette. */
  'update:modelValue': [value: boolean]
  /** A command was chosen; the palette has already asked to close. */
  select: [command: UiCommand]
}>()

/** Id of the list, for the combobox. */
const listId = `ui-command-${useId()}`

/** The text typed. */
const query = ref('')

/** Position of the highlighted entry. */
const cursor = ref(0)

/** The search field, focused on open. */
const input = ref<HTMLInputElement | null>(null)

/** The dialog panel, which traps focus while open. */
const panel = ref<HTMLElement | null>(null)

/** The entries that match what was typed, case-insensitively, in group order. */
const results = computed<UiCommand[]>(() => {
  const needle = query.value.trim().toLocaleLowerCase()
  const matching = needle ? props.commands.filter(command => command.label.toLocaleLowerCase().includes(needle)) : props.commands
  return props.groups.flatMap(group => matching.filter(command => command.group === group.key))
})

/** The matches split by group, each entry with its flat position. */
const sections = computed(() => {
  const indexed: IndexedCommand[] = results.value.map((command, index) => ({ command, index }))
  return props.groups
    .map(group => ({ key: group.key, title: group.title, entries: indexed.filter(entry => entry.command.group === group.key) }))
    .filter(section => section.entries.length > 0)
})

/** Id of the highlighted option, for the combobox. */
const activeId = computed(() => (results.value.length ? `${listId}-${cursor.value}` : undefined))

/**
 * Closes the palette.
 *
 * @returns Nothing.
 */
const close = (): void => {
  emit('update:modelValue', false)
}

/**
 * Moves the highlight, wrapping at both ends.
 *
 * @param step - +1 down, -1 up.
 * @returns Nothing.
 */
const move = (step: number): void => {
  const count = results.value.length
  if (!count) {
    return
  }
  cursor.value = (cursor.value + step + count) % count
}

/**
 * Chooses an entry and closes the palette.
 *
 * @param command - The entry; nothing happens without one.
 * @returns Nothing.
 */
const choose = (command: UiCommand | undefined): void => {
  if (!command) {
    return
  }
  close()
  emit('select', command)
}

useOverlay(() => props.modelValue, close, () => panel.value)

watch(query, () => {
  cursor.value = 0
})

watch(() => props.modelValue, (open) => {
  if (open) {
    query.value = ''
    cursor.value = 0
    nextTick(() => input.value?.focus())
  }
})
</script>
