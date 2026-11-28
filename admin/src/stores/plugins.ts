/**
 * Pinia store for managing installed plugins.
 *
 * Handles list, the preview of a ZIP before its install (what it asks for), install or upgrade (multipart ZIP), forced downgrade, remove, purge of the data a
 * removed plugin kept, the restart (asked for, then waited through until the server answers as a new process) and the registry (browse with search, category and page,
 * the update list, install or update from it). The only caller of
 * `usePluginsApi`; a refused load is kept as the API's own sentence in `error`, a refused install or
 * remove in `actionError`, never thrown.
 */

import { defineStore } from 'pinia'
import { computed, ref, shallowRef } from 'vue'
import type { Ref } from 'vue'
import { usePluginsApi } from '@/composables/apis/usePluginsApi'
import { useHealthApi } from '@/composables/apis/useHealthApi'
import { useSettingsApi } from '@/composables/apis/useSettingsApi'
import { errorCode, errorSentence, errorStatus } from '@/lib/errorHandler'
import { DEFAULT_PAGE_SIZE, RESTART_TIMEOUT_MS } from '@/lib/limits'
import { failedChangeOf } from '@/lib/pluginChange'
import { usePoller } from '@/composables/usePoller'
import { PollKind } from '@/types/poller'
import { runAction } from '@/lib/runAction'
import { PluginErrorCode, PluginRestartState, PluginStatus } from '@/types/plugin'
import { GATEWAY_OPTIONS, TRANSACTION_METHOD_OPTIONS } from '@/lib/constants'
import type {
  PluginActionOutcome,
  PluginActionResultDto,
  PluginChangeListener,
  PluginChangeProgressDto,
  PluginListItemDto,
  PluginPackagePreviewDto,
  PluginRegistryItemDto,
  PluginRegistryQuery,
  RegistryInstanceDto,
  PluginServersDto,
  PluginSlotWidgetBindingDto,
  RegistryDetailsState,
} from '@/types/plugin'
import type { Product } from '@/types/product'
import type { PaymentMethodNameDto } from '@/types/transaction'

/** HTTP status of an answer that names a missing resource. */
const NOT_FOUND_STATUS = 404

/**
 * Whether a refusal says the registry has no such plugin: the 404 status or the registry's not-found code.
 *
 * @param cause - The value caught from a rejected request.
 * @returns True for a not-found refusal.
 */
const isNotFound = (cause: unknown): boolean =>
  errorStatus(cause) === NOT_FOUND_STATUS || errorCode(cause) === PluginErrorCode.RegistryPluginNotFound

/**
 * Runs one action against its own error sink, so the outcome belongs to this call alone; the shared
 * sentence is then set to the same value for callers that only show the latest one.
 *
 * @param shared - The store's shared sentence ref, set to this call's sentence when it ends.
 * @param task - The request to run.
 * @returns The runner's result plus the sentence of this call.
 */
const runOwn = async <T>(
  shared: Ref<string | null>,
  task: () => Promise<T>,
): Promise<{ ok: true; value: T; error: null } | { ok: false; error: string | null }> => {
  /** This call's own sentence. */
  const own = ref<string | null>(null)
  const result = await runAction(own, task)
  shared.value = own.value
  return result.ok ? { ok: true, value: result.value, error: null } : { ok: false, error: own.value }
}

/** Holds the installed plugin list and whether a restart is pending. */
export const usePluginsStore = defineStore('plugins', () => {
  const api = usePluginsApi()

  /** Liveness probe: its process start instant tells when a restarted server is back. */
  const healthApi = useHealthApi()

  /** Products API: the only source of the products a widget can be bound to. */
  const productsApi = useSettingsApi()

  /** Installed plugin list, populated by {@link fetchAll}. */
  const plugins = ref<PluginListItemDto[]>([])

  /** True while any request is in flight. */
  const loading = ref(false)

  /** Sentence for the last failed load, null when none. */
  const error = ref<string | null>(null)

  /** Sentence for the last refused install or remove, null when none. */
  const actionError = ref<string | null>(null)

  /** Slot widgets with their product binding, by plugin id; each entry is filled by {@link fetchSlotWidgetsFor}. */
  const slotWidgets = ref<Record<string, PluginSlotWidgetBindingDto[]>>({})

  /** Every product a widget can be bound to, populated by {@link fetchSlotWidgetsFor}. */
  const productOptions = ref<Product[]>([])

  /** Sentence for the last failed load of one plugin's slot widgets or of the products, by plugin id; absent or null when none. */
  const slotWidgetsError = ref<Record<string, string | null>>({})

  /** Plugin ids whose slot widgets are loading; each plugin loads on its own. */
  const slotWidgetsLoading = ref<Record<string, boolean>>({})

  /** The servers each plugin serves with the modules it declares, by plugin id; each entry is filled by {@link fetchServersFor}. */
  const pluginServers = ref<Record<string, PluginServersDto>>({})

  /** Sentence for the last failed load of one plugin's servers, by plugin id; absent or null when none. */
  const pluginServersError = ref<Record<string, string | null>>({})

  /** Plugin ids whose servers are loading; each plugin loads on its own. */
  const pluginServersLoading = ref<Record<string, boolean>>({})

  /** Sentence for the last refused binding save, null when none. */
  const bindingError = ref<string | null>(null)

  /**
   * Whether a server restart is required for pending plugin changes to take effect.
   * Set to true after a successful install or remove, cleared after restart.
   */
  const requiresRestart = ref(false)

  /**
   * The archive the server refused as a downgrade, kept so the operator can force it after a
   * confirmation; null when no upload waits for that decision.
   */
  const downgradeFile = shallowRef<File | null>(null)

  /** Version the last install staged for the next restart, null when it staged nothing. */
  const stagedVersion = ref<string | null>(null)

  /** Whether the last install applied its change to the running server without a restart. */
  const reloaded = ref(false)

  /** Whether the last install made the host start its own restart, so the panel only has to wait for it. */
  const restarting = ref(false)

  /** The last step the server streamed for the install, update, removal or restart in flight; null before its first step. */
  const changeProgress = ref<PluginChangeProgressDto | null>(null)

  /**
   * Keeps each step a change streams, for the processing dialog.
   *
   * @param progress - The step that arrived.
   */
  const trackChange: PluginChangeListener = (progress) => {
    changeProgress.value = progress
  }

  /** Where the restart stands: no restart, waiting for the server to come back, back and running, or not back in time. */
  const restartState = ref<PluginRestartState>(PluginRestartState.Idle)

  /** The server's sentence when it refused the restart request itself, null otherwise. */
  const restartError = ref<string | null>(null)

  /** Ids of the plugins the restart applies: the ones that waited to load or to be replaced when it was asked for. */
  const restartingPluginIds = ref<string[]>([])

  /** Process start instant read right before the restart request; the server is back once it answers with another one. Null when it could not be read. */
  let restartBaseline: string | null = null

  /** Number of the restart wait that is current: a wait that finds a newer number stops, which is how it is cancelled. */
  let restartRun = 0

  /** Ends the restart wait that is running, at once; null when none runs. */
  let cancelRestartWait: (() => void) | null = null

  /**
   * Starts a new restart number and ends the wait of the old one at once, so its poll and its timeout stop now and
   * not on their next tick.
   *
   * @returns The new restart number.
   */
  const supersedeRestart = (): number => {
    restartRun += 1
    cancelRestartWait?.()
    return restartRun
  }

  /**
   * The archive the admin picked and the server described, waiting for the admin to confirm the install after reading
   * what it asks for; null when no upload waits for that decision.
   */
  const pendingFile = shallowRef<File | null>(null)

  /** What {@link pendingFile} asks for, as the server read it; null when nothing waits. */
  const preview = ref<PluginPackagePreviewDto | null>(null)

  /** The readable name of each stored gateway id, as the server named it; empty until {@link loadPaymentMethodNames} has read it. */
  const paymentMethodNames = ref<PaymentMethodNameDto[]>([])

  /** True while the gateway names are being read. */
  const paymentMethodNamesLoading = ref(false)

  /** Sentence for the last failed read of the gateway names, null when none. */
  const paymentMethodNamesError = ref<string | null>(null)

  /** Listings per registry page, as the server answered; 0 until the first page has loaded. */
  const registryPageSize = ref(0)

  /** The registry listings of the current page, populated by {@link fetchRegistry}. */
  const registryItems = ref<PluginRegistryItemDto[]>([])

  /** Listings matching the registry filter across all pages. */
  const registryTotal = ref(0)

  /** The registry filter: search text, category and page. */
  const registryQuery = ref<PluginRegistryQuery>({ search: '', category: '', page: 1, pageSize: DEFAULT_PAGE_SIZE })

  /** True while a registry page is loading. */
  const registryLoading = ref(false)

  /** Sentence for the last failed registry load, null when none. */
  const registryError = ref<string | null>(null)

  /** True when the server answered that the registry is switched off; the Browse tab is then hidden. */
  const registryDisabled = ref(false)

  /** Where this server stands with the registry, populated by {@link fetchRegistryInstance}; null until loaded. */
  const registryInstance = ref<RegistryInstanceDto | null>(null)

  /** True while the registration state is loading or a retry runs. */
  const registryInstanceBusy = ref(false)

  /** Sentence for the last failed load or retry of the registration state, null when none. */
  const registryInstanceError = ref<string | null>(null)

  /** Installed plugins the registry has a newer version of, populated by {@link fetchRegistryUpdates}. */
  const registryUpdates = ref<PluginRegistryItemDto[]>([])

  /** Sentence for the last failed load of the update list, null when none; kept off screen, the badges are only a hint. */
  const registryUpdatesError = ref<string | null>(null)

  /** True until the first check of the registry for updates has answered and while a later one runs; the cards hold a placeholder for the update state meanwhile. */
  const registryUpdatesChecking = ref(true)

  /** Sentence for the last refused registry install, null when none. */
  const registryInstallError = ref<string | null>(null)

  /** Plugin ids with a registry action (install or licence key change) in flight; each plugin is busy on its own. */
  const busyIds = ref<Record<string, boolean>>({})

  /** Sentence for the last refused licence key save or removal, null when none. */
  const licenceError = ref<string | null>(null)

  /** Registry details with their load state, by plugin id; filled by {@link fetchRegistryDetails}. */
  const registryDetails = ref<Record<string, RegistryDetailsState>>({})

  /** Id of the first plugin with an action in flight, null when none; kept for callers that show one busy card. */
  const registryInstallingId = computed<string | null>(() => Object.keys(busyIds.value).find(id => busyIds.value[id]) ?? null)

  /** The newer version the registry offers, by installed plugin id; drives the update badge. */
  const updateVersions = computed<Record<string, string>>(() =>
    Object.fromEntries(registryUpdates.value.map(item => [item.id, item.latestVersion])),
  )

  /** The plugins the restart applied that run, with the version the server now runs; filled once the plugin list is read after the restart. */
  const restartedPlugins = computed<PluginListItemDto[]>(() =>
    plugins.value.filter(p => p.status === PluginStatus.Loaded && restartingPluginIds.value.includes(p.id) && failedChangeOf(p) === null),
  )

  /** The plugins the restart applied whose new version failed to load; the host kept or restored the previous one. */
  const restartFailures = computed<PluginListItemDto[]>(() =>
    plugins.value.filter(p => restartingPluginIds.value.includes(p.id) && failedChangeOf(p) !== null),
  )

  /** The plugins that are on disk (loaded or refused): every row except a removed plugin that only keeps data. */
  const installed = computed<PluginListItemDto[]>(() => plugins.value.filter(p => p.status !== PluginStatus.Removed))

  /** Ids of removed plugins whose stored data the server still keeps; each can be purged. */
  const keptDataIds = computed<string[]>(() => plugins.value.filter(p => p.status === PluginStatus.Removed).map(p => p.id))

  /**
   * Raises the restart banner for an answer that needs a restart the host does not run by itself. Only ever raised: a
   * change that needs no restart must not hide the banner an earlier one still needs, and one the host restarts for
   * itself is waited for (see {@link followRestart}), not offered as a button.
   *
   * @param result - The answer of an install, update or removal.
   */
  const raiseRestart = (result: PluginActionResultDto): void => {
    if (result.requiresRestart && !result.restarting) {
      requiresRestart.value = true
    }
  }

  /**
   * Uploads one archive and records whether the server refused it as a downgrade.
   *
   * @param file - The ZIP file.
   * @param force - True to allow an older version than the installed one.
   * @returns The restart flag the server answered with.
   * @throws {ApiError} The refusal, rethrown so the caller's action runner keeps its sentence.
   */
  const uploadArchive = async (file: File, force: boolean) => {
    try {
      return await api.installPlugin(file, force, trackChange)
    } catch (cause) {
      if (errorCode(cause) === PluginErrorCode.DowngradeRefused) {
        downgradeFile.value = file
      }
      throw cause
    }
  }

  /**
   * Fetches the list of all installed plugins.
   *
   * @returns Resolves when the request is over; a refusal is left in `error`.
   */
  const fetchAll = async (): Promise<void> => {
    loading.value = true
    const result = await runAction(error, api.listPlugins)
    loading.value = false
    if (result.ok) {
      plugins.value = result.value
    }
  }

  /**
   * Loads the readable names of the stored gateway ids unless they are held or being read, for the screens that name a
   * payment method. A failed read leaves the names empty, and {@link paymentMethodLabel} then shows the method as stored.
   *
   * @returns Resolves once the request is over.
   */
  const loadPaymentMethodNames = async (): Promise<void> => {
    if (paymentMethodNames.value.length > 0 || paymentMethodNamesLoading.value) {
      return
    }
    paymentMethodNamesLoading.value = true
    const result = await runAction(paymentMethodNamesError, api.listPaymentMethodNames)
    paymentMethodNamesLoading.value = false
    if (result.ok) {
      paymentMethodNames.value = result.value
    }
  }

  /**
   * Names the payment method an invoice, a transaction or an order stores. A built-in method is translated; a gateway
   * plugin records a payment under its plugin id, so that id is shown with the name the server gave it (the installed
   * plugin's, the registry listing's, or the id made readable; ids are compared without case, older rows are not lower
   * case); any other method is shown as stored. Reactive on {@link paymentMethodNames}.
   *
   * @param method - The method as the API sent it.
   * @returns The name to show.
   */
  const paymentMethodLabel = (method: string): string =>
    [...GATEWAY_OPTIONS, ...TRANSACTION_METHOD_OPTIONS].find(option => option.value === method)?.label
    ?? paymentMethodNames.value.find(entry => entry.method.toLowerCase() === method.toLowerCase())?.name
    ?? method

  /**
   * Uploads and installs a plugin from a ZIP file, then refreshes the list. A newer version of an
   * installed plugin is staged by the server (see `stagedVersion` on the list item) and applied at
   * the restart. An older version is refused; the archive is then kept in `downgradeFile`.
   *
   * @param file - The ZIP file selected by the admin.
   * @param force - True to install a version older than the installed one.
   * @returns True when installed; false when refused (see `actionError`).
   */
  const install = async (file: File, force = false): Promise<boolean> => {
    loading.value = true
    changeProgress.value = null
    downgradeFile.value = null
    stagedVersion.value = null
    reloaded.value = false
    restarting.value = false
    const result = await runAction(actionError, () => uploadArchive(file, force))
    loading.value = false
    if (result.ok) {
      raiseRestart(result.value)
      stagedVersion.value = result.value.stagedVersion ?? null
      reloaded.value = result.value.reloaded
      restarting.value = result.value.restarting
      await fetchAll()
    }
    return result.ok
  }

  /**
   * Asks the server what an archive asks for (host access, capabilities, changelog, supported server versions) and
   * keeps the answer for the confirmation dialog. Nothing is installed.
   *
   * @param file - The ZIP file selected by the admin.
   * @returns True when the archive was described; false when refused (see `actionError`).
   */
  const inspect = async (file: File): Promise<boolean> => {
    loading.value = true
    pendingFile.value = null
    preview.value = null
    const result = await runAction(actionError, () => api.inspectPlugin(file))
    loading.value = false
    if (result.ok) {
      pendingFile.value = file
      preview.value = result.value
    }
    return result.ok
  }

  /**
   * Installs the archive waiting for confirmation, now that the admin confirmed it.
   *
   * @returns True when installed; false when nothing waits or the server refused it.
   */
  const confirmInstall = async (): Promise<boolean> => {
    const file = pendingFile.value
    pendingFile.value = null
    preview.value = null
    if (file === null) {
      return false
    }
    return install(file)
  }

  /** Drops the archive waiting for confirmation without installing it. */
  const dismissPreview = (): void => {
    pendingFile.value = null
    preview.value = null
  }

  /**
   * Installs the archive the server refused as a downgrade, now that the operator confirmed it.
   *
   * @returns True when installed; false when nothing waits or the server refused again.
   */
  const forceDowngrade = async (): Promise<boolean> => {
    const file = downgradeFile.value
    if (file === null) {
      return false
    }
    return install(file, true)
  }

  /** Drops the refused downgrade without installing it. */
  const dismissDowngrade = (): void => {
    downgradeFile.value = null
  }

  /**
   * Removes an installed plugin by its identifier; the plugin counts as busy (see {@link isBusy}) until the list is reloaded.
   *
   * @param id - Plugin identifier as declared in plugin.json.
   * @returns This call's outcome: `ok`, or the API's sentence in `error` (also left in `actionError`).
   */
  const remove = async (id: string): Promise<PluginActionOutcome> => {
    setBusy(id, true)
    changeProgress.value = null
    const result = await runOwn(actionError, () => api.removePlugin(id, trackChange))
    if (result.ok) {
      raiseRestart(result.value)
      // Removal keeps the plugin's data, so the reloaded list answers with a Removed row the operator can purge.
      await Promise.all([
        fetchAll(),
        // The Browse tab and the update badges must not keep offering Uninstall for what is gone; only a registry
        // that was already browsed needs the reload.
        ...(registryPageSize.value > 0 ? [fetchRegistry(), fetchRegistryUpdates()] : []),
      ])
    }
    setBusy(id, false)
    return { ok: result.ok, stagedVersion: null, reloaded: result.ok && result.value.reloaded, restarting: result.ok && result.value.restarting, error: result.error }
  }

  /**
   * Deletes the data a removed plugin kept.
   *
   * @param id - Plugin identifier as declared in plugin.json.
   * @returns True when purged; false when refused (see `actionError`).
   */
  const purge = async (id: string): Promise<boolean> => {
    loading.value = true
    const result = await runAction(actionError, () => api.purgePluginData(id))
    loading.value = false
    if (result.ok) {
      await fetchAll()
    }
    return result.ok
  }

  /**
   * Reads when the server process started.
   *
   * @returns The ISO instant, or null while nothing answers (the server is down or restarting).
   */
  const readProcessStartedAt = async (): Promise<string | null> => {
    try {
      return (await healthApi.getHealth()).processStartedAt
    } catch {
      // A server that is down, or a proxy that has no upstream yet, is the expected state of a restart: keep waiting.
      return null
    }
  }

  /**
   * Polls the liveness probe until the server answers as a new process, then reads the plugin list again. Ends in
   * Running, or in TimedOut once {@link RESTART_TIMEOUT_MS} of wall clock time has passed: a timer of its own ends it,
   * so a hidden tab (whose poll is paused) still ends the wait on time. A newer restart number cancels it at once.
   *
   * @param run - The restart number this wait belongs to.
   * @returns Resolves when the wait is over or cancelled.
   */
  const waitForRestart = (run: number): Promise<void> => {
    restartState.value = PluginRestartState.Restarting
    const deadline = Date.now() + RESTART_TIMEOUT_MS
    return new Promise<void>((resolve) => {
      /** Whether the wait is over, so a probe that answers after it is ignored. */
      let over = false

      /** The wait's own poller: it reads only after a full interval, because the old process still answers for a moment while it drains. */
      const poller = usePoller({
        kind: PollKind.ServerRestart,
        immediate: false,
        /** Checks one batch of plugins for an update. */
        tick: async () => {
          const startedAt = await readProcessStartedAt()
          if (over) {
            return
          }
          if (startedAt !== null && startedAt !== restartBaseline) {
            end()
            await fetchAll()
            if (run === restartRun) {
              requiresRestart.value = false
              restartState.value = PluginRestartState.Running
            }
            resolve()
          } else if (Date.now() >= deadline) {
            timeOut()
          }
        },
      })

      /** The timeout: the wall clock does not stop with the tab, so this runs although the poll is paused. */
      const deadlineTimer = setTimeout(() => timeOut(), RESTART_TIMEOUT_MS)

      /**
       * Stops the poll and the timeout and forgets this wait.
       *
       * @returns Nothing.
       */
      const end = (): void => {
        over = true
        poller.stop()
        clearTimeout(deadlineTimer)
        if (cancelRestartWait === cancel) {
          cancelRestartWait = null
        }
      }

      /**
       * Ends the wait in TimedOut.
       *
       * @returns Nothing.
       */
      const timeOut = (): void => {
        if (over) {
          return
        }
        end()
        restartState.value = PluginRestartState.TimedOut
        resolve()
      }

      /**
       * Ends the wait because a newer restart took over; the state is that restart's to set.
       *
       * @returns Nothing.
       */
      const cancel = (): void => {
        end()
        resolve()
      }

      cancelRestartWait = cancel
      poller.start()
    })
  }

  /**
   * Enters the Restarting state: cancels any earlier wait, clears the last refusal and notes which plugins the restart
   * applies. The state changes in the same tick, so the screen's dialogs hand over without a gap.
   *
   * @returns The restart number the wait that follows belongs to.
   */
  const enterRestart = (): number => {
    supersedeRestart()
    restartError.value = null
    restartState.value = PluginRestartState.Restarting
    restartingPluginIds.value = plugins.value
      .filter(p => p.status === PluginStatus.Loaded && (!p.isLoaded || p.stagedVersion !== null))
      .map(p => p.id)
    return restartRun
  }

  /**
   * Waits for a restart the host started by itself (an install, update or removal answered `restarting`): takes the
   * health baseline, enters Restarting and polls like {@link restart}, without posting a restart request.
   *
   * @returns Resolves when the server is back (Running) or did not come back in time (TimedOut).
   */
  const followRestart = async (): Promise<void> => {
    const run = enterRestart()
    restartBaseline = await readProcessStartedAt()
    if (run === restartRun) {
      await waitForRestart(run)
    }
  }

  /**
   * Restarts the server so staged plugin changes take effect, then waits until it answers as a new process. A server
   * that drops the connection while it goes down is expected; one that refuses the request ends the flow with its
   * sentence in `restartError`.
   *
   * @returns Resolves when the server is back (Running), did not come back in time (TimedOut) or refused (Idle).
   */
  const restart = async (): Promise<void> => {
    changeProgress.value = null
    const run = enterRestart()
    restartBaseline = await readProcessStartedAt()
    try {
      await api.restartServer(trackChange)
    } catch (cause) {
      // An answer with a status is a refusal; no answer at all is the server already going down.
      if (errorStatus(cause) !== null) {
        restartError.value = errorSentence(cause)
        restartState.value = PluginRestartState.Idle
        return
      }
    }
    if (run === restartRun) {
      await waitForRestart(run)
    }
  }

  /**
   * Waits again for the server after a wait timed out, against the same process start instant, without asking for another restart.
   *
   * @returns Resolves when the server is back or the wait timed out again.
   */
  const retryRestartWait = async (): Promise<void> => {
    await waitForRestart(supersedeRestart())
  }

  /** Ends the restart flow: stops any wait and returns to Idle. Called when the operator closes the result and when the dialog goes away. */
  const resetRestart = (): void => {
    supersedeRestart()
    restartState.value = PluginRestartState.Idle
    restartingPluginIds.value = []
  }

  /**
   * Fetches the slot widgets of one plugin with their product binding, then the products they can be
   * bound to. The error is kept for that plugin only. A plugin that is not loaded declares nothing the server can list.
   *
   * @param id - Plugin identifier as declared in plugin.json.
   * @returns Resolves when the requests are over; a refusal is left in `slotWidgetsError` under the plugin id.
   */
  const fetchSlotWidgetsFor = async (id: string): Promise<void> => {
    slotWidgetsLoading.value = { ...slotWidgetsLoading.value, [id]: true }
    /** Local sink so one plugin's refusal does not touch another's state. */
    const failure = ref<string | null>(null)
    const widgets = await runAction(failure, () => api.listSlotWidgets(id))
    if (widgets.ok) {
      slotWidgets.value = { ...slotWidgets.value, [id]: widgets.value }
      const products = await runAction(failure, productsApi.listProducts)
      if (products.ok) {
        productOptions.value = products.value
      }
    }
    slotWidgetsError.value = { ...slotWidgetsError.value, [id]: failure.value }
    slotWidgetsLoading.value = { ...slotWidgetsLoading.value, [id]: false }
  }

  /**
   * Fetches the servers one panel plugin serves. The error is kept for that plugin only; a plugin that serves no server module
   * answers empty lists, which the settings page reads as "no servers section".
   *
   * @param id - Plugin identifier as declared in plugin.json.
   * @returns Resolves when the request is over; a refusal is left in `pluginServersError` under the plugin id.
   */
  const fetchServersFor = async (id: string): Promise<void> => {
    pluginServersLoading.value = { ...pluginServersLoading.value, [id]: true }
    /** Local sink so one plugin's refusal does not touch another's state. */
    const failure = ref<string | null>(null)
    const served = await runAction(failure, () => api.listPluginServers(id))
    if (served.ok) {
      pluginServers.value = { ...pluginServers.value, [id]: served.value }
    }
    pluginServersError.value = { ...pluginServersError.value, [id]: failure.value }
    pluginServersLoading.value = { ...pluginServersLoading.value, [id]: false }
  }

  /**
   * Saves the products one slot widget is bound to, then reloads the widgets so the list shows
   * what the server kept (unknown or deleted products are dropped on save).
   *
   * @param pluginId - Plugin that declares the widget.
   * @param widget - The widget being bound.
   * @param productIds - Product ids to bind it to; empty clears the operator binding.
   * @returns True when saved; false when refused (see `bindingError`).
   */
  const saveSlotWidgetProducts = async (
    pluginId: string,
    widget: PluginSlotWidgetBindingDto,
    productIds: number[],
  ): Promise<boolean> => {
    const result = await runAction(
      bindingError,
      () => api.saveSlotWidgetProducts(pluginId, widget.slotId, widget.widgetId, { productIds }),
    )
    if (result.ok) {
      await fetchSlotWidgetsFor(pluginId)
    }
    return result.ok
  }

  /**
   * Runs a registry request; the server's "registry is switched off" answer is recorded in
   * `registryDisabled` and read as an empty result instead of a failure.
   *
   * @param task - The registry request.
   * @param whenDisabled - The value to use when the registry is off.
   * @returns The response, or `whenDisabled`.
   * @throws {ApiError} Every other refusal, rethrown so the caller's action runner keeps its sentence.
   */
  const guardRegistry = async <T>(task: () => Promise<T>, whenDisabled: T): Promise<T> => {
    try {
      return await task()
    } catch (cause) {
      if (errorCode(cause) === PluginErrorCode.RegistryDisabled) {
        registryDisabled.value = true
        return whenDisabled
      }
      throw cause
    }
  }

  /**
   * Loads the registry page the current filter names.
   *
   * @returns Resolves when the request is over; a refusal is left in `registryError`.
   */
  const fetchRegistry = async (): Promise<void> => {
    registryLoading.value = true
    const result = await runAction(registryError, () =>
      guardRegistry(() => api.browseRegistry(registryQuery.value), { items: [], total: 0, pageSize: registryPageSize.value }),
    )
    registryLoading.value = false
    // A failed load must not leave the previous page on show beside the error.
    registryItems.value = result.ok ? result.value.items : []
    registryTotal.value = result.ok ? result.value.total : 0
    if (result.ok) {
      registryPageSize.value = result.value.pageSize
    }
  }

  /**
   * Changes the registry filter and reloads. A new search text or category starts again at page 1;
   * a page change keeps the filter.
   *
   * @param change - The members of the filter to change.
   * @returns Resolves when the reload is over.
   */
  const setRegistryFilter = async (change: Partial<PluginRegistryQuery>): Promise<void> => {
    const resetsPage = change.search !== undefined || change.category !== undefined
    registryQuery.value = { ...registryQuery.value, ...(resetsPage ? { page: 1 } : {}), ...change }
    await fetchRegistry()
  }

  /**
   * Loads the installed plugins the registry has an update for. A failure leaves the list empty:
   * the badge is a hint, not a reason to show an error.
   *
   * @returns Resolves when the request is over.
   */
  const fetchRegistryUpdates = async (): Promise<void> => {
    registryUpdatesChecking.value = true
    try {
      const result = await runAction(registryUpdatesError, () => guardRegistry(api.listRegistryUpdates, []))
      registryUpdates.value = result.ok ? result.value : []
    } finally {
      registryUpdatesChecking.value = false
    }
  }

  /**
   * Loads where this server stands with the plugin registry. A registry that is switched off leaves it empty.
   *
   * @returns Resolves when the request is over; a refusal is left in `registryInstanceError`.
   */
  const fetchRegistryInstance = async (): Promise<void> => {
    registryInstanceBusy.value = true
    const result = await runAction(registryInstanceError, () => guardRegistry<RegistryInstanceDto | null>(api.getRegistryInstance, null))
    registryInstanceBusy.value = false
    if (result.ok) {
      registryInstance.value = result.value
    }
  }

  /**
   * Registers this server with the registry again at once. A run that fails is still an answer: the state it
   * returns carries the code and the sentence, and only a refusal of the call itself lands in `registryInstanceError`.
   *
   * @returns Resolves when the run is over.
   */
  const retryRegistryInstance = async (): Promise<void> => {
    registryInstanceBusy.value = true
    const result = await runAction(registryInstanceError, () => guardRegistry<RegistryInstanceDto | null>(api.retryRegistryInstance, null))
    registryInstanceBusy.value = false
    if (result.ok) {
      registryInstance.value = result.value
    }
  }

  /**
   * Whether a registry action is in flight for one plugin; other plugins stay usable meanwhile.
   *
   * @param id - Plugin id as listed by the registry.
   * @returns True while that plugin is busy.
   */
  const isBusy = (id: string): boolean => busyIds.value[id] === true

  /**
   * Marks one plugin busy or idle.
   *
   * @param id - Plugin id as listed by the registry.
   * @param busy - True to mark busy; false to clear.
   */
  const setBusy = (id: string, busy: boolean): void => {
    if (busy) {
      busyIds.value = { ...busyIds.value, [id]: true }
      return
    }
    const rest = { ...busyIds.value }
    delete rest[id]
    busyIds.value = rest
  }

  /**
   * Loads the details of one registry plugin into {@link registryDetails}. The previous details stay
   * on show while a reload runs; a refusal is kept as the sentence of that plugin only, except a not-found answer, which sets `notFound`.
   *
   * @param id - Plugin id as listed by the registry.
   * @returns Resolves when the request is over.
   */
  const fetchRegistryDetails = async (id: string): Promise<void> => {
    const previous = registryDetails.value[id]?.details ?? null
    registryDetails.value = { ...registryDetails.value, [id]: { details: previous, loading: true, error: null, errorCode: null, notFound: false } }
    /** Local sink so one plugin's refusal does not touch another's state. */
    const failure = ref<string | null>(null)
    let notFound = false
    let failureCode: string | null = null
    const result = await runAction(failure, async () => {
      try {
        return await api.getRegistryDetails(id)
      } catch (cause) {
        notFound = isNotFound(cause)
        failureCode = errorCode(cause)
        throw cause
      }
    })
    registryDetails.value = {
      ...registryDetails.value,
      // A plugin the registry does not know is not a failure to retry: no sentence, no stale details.
      [id]: notFound
        ? { details: null, loading: false, error: null, errorCode: null, notFound: true }
        : {
          details: result.ok ? result.value : previous,
          loading: false,
          error: failure.value,
          errorCode: result.ok ? null : failureCode,
          notFound: false,
        },
    }
  }

  /**
   * Stores the licence key of a registry plugin, then reloads its details so `hasLicenceKey` is current.
   *
   * @param id - Plugin id as listed by the registry.
   * @param key - The licence key.
   * @returns This call's outcome: `ok`, or the API's sentence in `error` (also left in `licenceError`).
   */
  const saveLicenceKey = async (id: string, key: string): Promise<PluginActionOutcome> => {
    setBusy(id, true)
    const result = await runOwn(licenceError, () => api.saveLicenceKey(id, { key }))
    if (result.ok) {
      await fetchRegistryDetails(id)
    }
    setBusy(id, false)
    return { ok: result.ok, stagedVersion: null, reloaded: false, restarting: false, error: result.error }
  }

  /**
   * Removes the stored licence key of a registry plugin, then reloads its details.
   *
   * @param id - Plugin id as listed by the registry.
   * @returns This call's outcome: `ok`, or the API's sentence in `error` (also left in `licenceError`).
   */
  const removeLicenceKey = async (id: string): Promise<PluginActionOutcome> => {
    setBusy(id, true)
    const result = await runOwn(licenceError, () => api.removeLicenceKey(id))
    if (result.ok) {
      await fetchRegistryDetails(id)
    }
    setBusy(id, false)
    return { ok: result.ok, stagedVersion: null, reloaded: false, restarting: false, error: result.error }
  }

  /**
   * Installs a plugin from the registry, or stages its upgrade, then refreshes the lists.
   *
   * @param id - Plugin id as listed by the registry.
   * @param version - Version to install.
   * @param allowDowngrade - True to allow a version older than the installed one.
   * @returns This call's outcome: `ok`, the version it staged, or the API's sentence in `error`
   *   (the shared `stagedVersion` and `registryInstallError` follow the latest call).
   */
  const installFromRegistry = async (id: string, version: string, allowDowngrade = false): Promise<PluginActionOutcome> => {
    setBusy(id, true)
    changeProgress.value = null
    stagedVersion.value = null
    const result = await runOwn(registryInstallError, () => api.installFromRegistry(id, { version, allowDowngrade }, trackChange))
    let staged: string | null = null
    if (result.ok) {
      raiseRestart(result.value)
      staged = result.value.stagedVersion ?? null
      stagedVersion.value = staged
      await Promise.all([
        fetchAll(),
        fetchRegistry(),
        fetchRegistryUpdates(),
        // Only a plugin whose details are on show needs them reloaded.
        ...(registryDetails.value[id] === undefined ? [] : [fetchRegistryDetails(id)]),
      ])
    }
    setBusy(id, false)
    return { ok: result.ok, stagedVersion: staged, reloaded: result.ok && result.value.reloaded, restarting: result.ok && result.value.restarting, error: result.error }
  }

  return {
    plugins, loading, error, actionError, requiresRestart, downgradeFile, stagedVersion, reloaded, changeProgress, restartState, restartError, restartedPlugins, restartFailures, restarting, pendingFile, preview, installed, keptDataIds, slotWidgets, productOptions, slotWidgetsError, slotWidgetsLoading, pluginServers, pluginServersError, pluginServersLoading, bindingError,
    registryPageSize, registryItems, registryTotal, registryQuery, registryLoading, registryError, registryDisabled, registryUpdates, registryUpdatesError, registryUpdatesChecking,
    registryInstallError, registryInstallingId, updateVersions, licenceError, registryDetails,
    registryInstance, registryInstanceBusy, registryInstanceError,
    isBusy, fetchRegistryDetails, saveLicenceKey, removeLicenceKey,
    fetchRegistry, setRegistryFilter, fetchRegistryUpdates, fetchRegistryInstance, retryRegistryInstance, installFromRegistry,
    fetchAll, loadPaymentMethodNames, paymentMethodLabel, inspect, confirmInstall, dismissPreview, install, forceDowngrade, dismissDowngrade, remove, purge, restart, followRestart, retryRestartWait, resetRestart, fetchSlotWidgetsFor, fetchServersFor, saveSlotWidgetProducts,
  }
})
