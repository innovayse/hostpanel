/**
 * The client's controls for the virtual server behind one of their services: what the service
 * offers, the live usage, and the actions (power, rebuild, root password, console).
 *
 * State lives in the calling component's scope, not in a store: the one-time root password a
 * rebuild or a reset answers with must not outlive the screen that shows it, so it is cleared when
 * the scope ends and is never written to a store, to storage, to the address or to a log. The same
 * holds for the console address, which is opened at once and kept nowhere, and for a console endpoint's password, which is
 * kept for one showing and cleared with the scope.
 *
 * Call it from `setup`; it registers its own cleanup with the current effect scope.
 *
 * @module composables/useMyServerActions
 */

import { computed, onScopeDispose, readonly, ref } from 'vue'
import { useClientApi } from '~/composables/apis/useClientApi'
import { apiErrorCode, apiErrorMessage, PortalErrorCode } from '~/lib/errorHandler'
import { ActionOutcome } from '~/types/actionoutcome'
import type {
  ServerPowerAction, VirtualServerCapabilities, VirtualServerConsoleEndpoint, VirtualServerImage, VirtualServerUsage
} from '~/types/virtualserver'
import { VirtualServerAction } from '~/types/virtualserver'

/** The features of the window opened onto the console: no `window.opener`, no `Referer`. */
const CONSOLE_WINDOW_FEATURES = 'noopener,noreferrer'

/**
 * Controls of the virtual server of one service.
 *
 * @param serviceId - The id of the service whose server is controlled.
 * @returns Reactive capabilities, usage, images, one-time root password, error sentence and
 *   in-flight action, which actions are on offer, and the functions that read and act.
 */
export const useMyServerActions = (serviceId: string) => {
  /** The client endpoints. */
  const api = useClientApi()

  /** What the service offers; null until read, or when it could not be read. */
  const capabilities = ref<VirtualServerCapabilities | null>(null)

  /** The last live reading; null until read. */
  const usage = ref<VirtualServerUsage | null>(null)

  /** The API's sentence when the usage could not be read. */
  const usageError = ref('')

  /** Whether a usage reading is in flight. */
  const usageLoading = ref(false)

  /** The images the server can be rebuilt from. */
  const images = ref<VirtualServerImage[]>([])

  /** The new root password of the last rebuild or reset, until dismissed; kept nowhere else. */
  const rootPassword = ref<string | null>(null)

  /** The host, port and password of the last console opened in endpoint form, until dismissed; kept nowhere else. */
  const consoleEndpoint = ref<VirtualServerConsoleEndpoint | null>(null)

  /** The API's sentence when the last action was refused. */
  const error = ref('')

  /** The action in flight, null when none; one runs at a time. */
  const running = ref<VirtualServerAction | null>(null)

  /** Actions the panel answered "not supported" to; they are no longer offered. */
  const unsupported = ref<VirtualServerAction[]>([])

  /** Whether the owning scope has ended, so a late answer is dropped instead of kept. */
  let disposed = false

  /**
   * Whether the UI offers an action: the backend lists it and the panel has not refused it as unsupported.
   *
   * @param action - The action.
   * @returns True when the action is on offer.
   */
  const isOffered = (action: VirtualServerAction): boolean => {
    const offer = capabilities.value
    return Boolean(offer?.isVirtualServer && offer.actions.includes(action) && !unsupported.value.includes(action))
  }

  /** Which actions the UI offers. */
  const offered = computed<Record<VirtualServerAction, boolean>>(() => ({
    [VirtualServerAction.Start]: isOffered(VirtualServerAction.Start),
    [VirtualServerAction.Stop]: isOffered(VirtualServerAction.Stop),
    [VirtualServerAction.Reboot]: isOffered(VirtualServerAction.Reboot),
    [VirtualServerAction.ForcePowerOff]: isOffered(VirtualServerAction.ForcePowerOff),
    [VirtualServerAction.Rebuild]: isOffered(VirtualServerAction.Rebuild),
    [VirtualServerAction.ResetRootPassword]: isOffered(VirtualServerAction.ResetRootPassword),
    [VirtualServerAction.Console]: isOffered(VirtualServerAction.Console),
    [VirtualServerAction.Usage]: isOffered(VirtualServerAction.Usage)
  }))

  /** Whether the service is a virtual server the client may control or watch. */
  const isVirtualServer = computed(() => capabilities.value?.isVirtualServer === true)

  /** Whether the server has no root password and is reached only with the SSH key it was ordered with. */
  const sshKeyOnly = computed(() => capabilities.value?.sshKeyOnly === true)

  /** Whether live usage may be read. */
  const canViewUsage = computed(() => offered.value[VirtualServerAction.Usage])

  /**
   * Reads what the service offers. A failed read leaves the service looking like no virtual server,
   * so nothing the backend did not offer is ever shown.
   *
   * @returns Resolves when the read has ended.
   */
  const loadCapabilities = async (): Promise<void> => {
    try {
      const read = await api.fetchServerCapabilities(serviceId)
      capabilities.value = disposed ? null : read
    } catch {
      capabilities.value = null
    }
  }

  /**
   * Reads the live usage, when the service allows it. A refusal lands in {@link usageError}.
   *
   * @returns Resolves when the read has ended.
   */
  const loadUsage = async (): Promise<void> => {
    if (!canViewUsage.value) {
      return
    }
    usageLoading.value = true
    usageError.value = ''
    try {
      const read = await api.fetchServerUsage(serviceId)
      usage.value = disposed ? null : read
    } catch (e: unknown) {
      usageError.value = apiErrorMessage(e)
    } finally {
      usageLoading.value = false
    }
  }

  /**
   * Reads the images a rebuild can use, when the service offers a rebuild. A refusal lands in {@link error}.
   *
   * @returns Resolves when the read has ended.
   */
  const loadImages = async (): Promise<void> => {
    if (!offered.value[VirtualServerAction.Rebuild]) {
      return
    }
    try {
      const read = await api.fetchServerImages(serviceId)
      images.value = disposed ? [] : read
    } catch (e: unknown) {
      error.value = apiErrorMessage(e)
    }
  }

  /**
   * Runs one action: one at a time, with its in-flight flag, and with its refusal turned into a
   * sentence, except "not supported", which takes the action off the screen instead.
   *
   * @param action - The action being run.
   * @param request - The call, which also keeps whatever the answer carries.
   * @returns How the attempt ended; a second action while one runs is not started and counts as failed.
   */
  const perform = async (action: VirtualServerAction, request: () => Promise<void>): Promise<ActionOutcome> => {
    if (running.value !== null) {
      return ActionOutcome.Failed
    }
    running.value = action
    error.value = ''
    try {
      await request()
      return ActionOutcome.Succeeded
    } catch (e: unknown) {
      if (apiErrorCode(e) === PortalErrorCode.PanelOperationNotSupported) {
        unsupported.value = [...unsupported.value, action]
      } else {
        error.value = apiErrorMessage(e)
      }
      return ActionOutcome.Failed
    } finally {
      running.value = null
    }
  }

  /**
   * Runs a power action and, when it worked, reads the usage again to show the new state.
   *
   * @param action - Start, stop, reboot or force power off.
   * @returns How the attempt ended.
   */
  const power = async (
    action: ServerPowerAction
  ): Promise<ActionOutcome> => {
    const outcome = await perform(action, async () => {
      await api.runServerPowerAction(serviceId, action)
    })
    if (outcome === ActionOutcome.Succeeded) {
      await loadUsage()
    }
    return outcome
  }

  /**
   * Powers the server on.
   *
   * @returns How the attempt ended.
   */
  const start = (): Promise<ActionOutcome> => power(VirtualServerAction.Start)

  /**
   * Shuts the server down gracefully.
   *
   * @returns How the attempt ended.
   */
  const stop = (): Promise<ActionOutcome> => power(VirtualServerAction.Stop)

  /**
   * Cuts the server's power at once, without a guest shutdown. Only offered when the plugin supports it and the product allows it.
   *
   * @returns How the attempt ended.
   */
  const forcePowerOff = (): Promise<ActionOutcome> => power(VirtualServerAction.ForcePowerOff)

  /**
   * Restarts the server.
   *
   * @returns How the attempt ended.
   */
  const reboot = (): Promise<ActionOutcome> => power(VirtualServerAction.Reboot)

  /**
   * Reinstalls the server from an image and keeps the new root password for one showing.
   *
   * @param imageId - The id of the image, from {@link images}.
   * @returns How the attempt ended.
   */
  const rebuild = async (imageId: string): Promise<ActionOutcome> => {
    const outcome = await perform(VirtualServerAction.Rebuild, async () => {
      const secret = await api.rebuildServer(serviceId, imageId)
      rootPassword.value = disposed ? null : secret.password
    })
    if (outcome === ActionOutcome.Succeeded) {
      await loadUsage()
    }
    return outcome
  }

  /**
   * Issues a new root password and keeps it for one showing.
   *
   * @returns How the attempt ended.
   */
  const resetRootPassword = (): Promise<ActionOutcome> =>
    perform(VirtualServerAction.ResetRootPassword, async () => {
      const secret = await api.resetServerRootPassword(serviceId)
      rootPassword.value = disposed ? null : secret.password
    })

  /**
   * Opens the console. The address form opens in a new window at once and is kept nowhere; the endpoint form (host, port and
   * password to connect to with a client of the reader's own) is kept for one showing, until dismissed or the scope ends.
   *
   * @returns How the attempt ended.
   */
  const openConsole = (): Promise<ActionOutcome> =>
    perform(VirtualServerAction.Console, async () => {
      const { url, endpoint } = await api.openServerConsole(serviceId)
      if (disposed) {
        return
      }
      consoleEndpoint.value = endpoint ?? null
      if (url) {
        window.open(url, '_blank', CONSOLE_WINDOW_FEATURES)
      }
    })

  /**
   * Forgets the console endpoint, and its password, on screen.
   *
   * @returns Nothing.
   */
  const dismissConsoleEndpoint = (): void => {
    consoleEndpoint.value = null
  }

  /**
   * Forgets the root password on screen.
   *
   * @returns Nothing.
   */
  const dismissRootPassword = (): void => {
    rootPassword.value = null
  }

  onScopeDispose(() => {
    disposed = true
    rootPassword.value = null
    consoleEndpoint.value = null
  })

  return {
    capabilities,
    isVirtualServer,
    sshKeyOnly,
    canViewUsage,
    offered,
    usage,
    usageError,
    usageLoading,
    images,
    rootPassword: readonly(rootPassword),
    consoleEndpoint: readonly(consoleEndpoint),
    error,
    running,
    loadCapabilities,
    loadUsage,
    loadImages,
    start,
    stop,
    forcePowerOff,
    reboot,
    rebuild,
    resetRootPassword,
    openConsole,
    dismissRootPassword,
    dismissConsoleEndpoint
  }
}
