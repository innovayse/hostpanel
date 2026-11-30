/**
 * The create / edit flow shared by the full-page create / edit forms (storefront content, tax rules, currencies): edit mode from the
 * route, loading the stored entry into the form (again when the route's key changes, dropping an answer that is no longer awaited),
 * the dirty flag, saving through the store and returning to the list.
 */

import { computed, onMounted, ref, watch } from 'vue'
import type { ComputedRef, Ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import { useFormDirty } from '@/composables/useFormDirty'

/** What identifies the entry of a form: the route param that carries its key and how the key is read from it. */
export interface EntityRouteKey<TKey extends string | number> {
  /** Name of the route param holding the key. */
  param: string
  /** Reads the key out of the param's text. */
  parse: (raw: string) => TKey
  /** i18n key of the sentence shown when the entry does not exist; it receives the key as `{key}`. */
  notFound: string
}

/** The key of an entry that is addressed by a numeric `id` route param. */
export const NUMERIC_ID_ROUTE_KEY: EntityRouteKey<number> = { param: 'id', parse: Number, notFound: 'shared.entryNotFound' }

/** What the flow needs from the form that uses it. */
export interface EntityFormOptions<TItem, TPayload, TKey extends string | number> {
  /** The store of the entity: reads, creates and updates it, and exposes the sentences of what it refused. */
  store: {
    /** Finds the entry to edit; undefined when it is missing or the read was refused. */
    fetchOne: (key: TKey) => Promise<TItem | undefined>
    /** Creates an entry; answers its key, or null when refused. */
    create: (payload: TPayload) => Promise<TKey | null>
    /** Updates an entry; answers false when refused. */
    update: (key: TKey, payload: TPayload) => Promise<boolean>
    /** Sentence for the last refused create or update, as a store exposes it (unwrapped). */
    actionError: string | null
    /** Sentence for the last failed load, as a store exposes it (unwrapped). */
    error: string | null
    /** Clears every earlier refusal. */
    resetErrors: () => void
  }
  /** The route param of the entry's key; its presence makes the form an edit form. */
  routeKey: EntityRouteKey<TKey>
  /** The reactive form state; any deep change marks the form dirty. */
  form: object
  /** Route of the list page, where a save or cancel returns. */
  listPath: string
  /** Copies a stored entry into the form. */
  populate: (item: TItem) => void
  /** Builds the payload from the form. */
  build: () => TPayload
}

/** What {@link useEntityForm} hands the form view. */
export interface EntityForm {
  /** Whether the route carries an entry id. */
  isEditMode: ComputedRef<boolean>
  /** True while the stored entry is loading. */
  loadingEntry: Ref<boolean>
  /** True while the form is being saved. */
  saving: Ref<boolean>
  /** Sentence for a failed load of the stored entry, null when none. */
  loadError: Ref<string | null>
  /** Sentence for a refused save, null when none. */
  saveError: Ref<string | null>
  /** Loads the stored entry again after a refused load. */
  reload: () => Promise<void>
  /** True when the form has edits not yet saved. */
  isDirty: Ref<boolean>
  /** Saves the form and, on success, resolves once the list is shown again. */
  save: () => Promise<void>
  /** Returns to the list; the unsaved-changes guard asks first when needed. */
  cancel: () => void
}

/**
 * Creates the create / edit flow of one content form.
 *
 * @param options - The store, the route key, the form state and the two converters.
 * @returns The flow's state and its two actions.
 */
export const useEntityForm = <TItem, TPayload, TKey extends string | number>(
  options: EntityFormOptions<TItem, TPayload, TKey>,
): EntityForm => {
  const { t } = useI18n()
  const route = useRoute()
  const router = useRouter()

  /** The route's raw key text, empty on the create route. */
  const rawKey = computed<string>(() => {
    const raw = route.params[options.routeKey.param]
    return typeof raw === 'string' ? raw : ''
  })

  /** Whether the route carries an entry key. */
  const isEditMode = computed<boolean>(() => rawKey.value !== '')

  /** Identity of the latest load; an answer that finds another one here is stale and is dropped. */
  let latestLoad = 0

  /** True while the stored entry is loading. */
  const loadingEntry = ref(false)

  /** True while the form is being saved. */
  const saving = ref(false)

  /** Sentence for a failed load of the stored entry, null when none. */
  const loadError = ref<string | null>(null)

  /** Sentence for a refused save, null when none. */
  const saveError = ref<string | null>(null)

  /** The edits not yet saved, and the way to declare the form clean. */
  const { isDirty, settle } = useFormDirty(options.form)

  /** Loads the stored entry into the form; a refusal or a missing entry is kept in `loadError`. */
  const reload = async (): Promise<void> => {
    const load = ++latestLoad
    loadError.value = null
    loadingEntry.value = true
    const key = options.routeKey.parse(rawKey.value)
    const item = await options.store.fetchOne(key)
    if (load !== latestLoad) {
      // The route moved on while this answer was on its way: it belongs to an entry the form no longer shows.
      return
    }
    loadingEntry.value = false
    if (!item) {
      // A refused load carries the API's own sentence; "not found" is only for a list that loaded without the entry.
      loadError.value = options.store.error ?? t(options.routeKey.notFound, { key })
      return
    }
    options.populate(item)
    await settle()
  }

  onMounted(async () => {
    // Sentences left by another form or page must not show up on this one.
    options.store.resetErrors()
    if (isEditMode.value) {
      await reload()
    }
  })

  // The same form instance serves /x/1/edit and /x/2/edit; a new key loads its entry, and leaving for the create route
  // drops the load still in flight.
  watch(rawKey, async () => {
    if (isEditMode.value) {
      await reload()
    } else {
      latestLoad++
      loadingEntry.value = false
    }
  })

  /** Saves the form through the store and returns to the list on success. */
  const save = async (): Promise<void> => {
    saving.value = true
    saveError.value = null
    const payload = options.build()
    let saved: boolean
    if (isEditMode.value) {
      saved = await options.store.update(options.routeKey.parse(rawKey.value), payload)
    } else {
      saved = (await options.store.create(payload)) !== null
    }
    saving.value = false
    if (saved) {
      await settle()
      await router.push(options.listPath)
    } else {
      saveError.value = options.store.actionError
    }
  }

  /** Returns to the list; the unsaved-changes guard asks first if needed. */
  const cancel = (): void => {
    void router.push(options.listPath)
  }

  return { isEditMode, loadingEntry, saving, loadError, saveError, isDirty, reload, save, cancel }
}
