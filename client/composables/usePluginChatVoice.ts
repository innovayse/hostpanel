/**
 * The microphone of a plugin chat. A press records a spoken message; while the reader speaks, the clip so far is sent to
 * the block's `voice` route (`{ audio, mimeType }` → `{ text }`) every moment, so the words appear in the message field
 * as they are said. Once the reader has been quiet for 3 seconds the recording stops by itself, the whole clip is turned
 * into text once more and that text stays in the field. Nothing is sent as a message; the reader reads it and sends it.
 *
 * With hands-free on, the chat listens for "Hi Sonik": every phrase the microphone hears is turned into text, and the
 * one that holds the wake phrase starts a message recording (what was said after it is kept). The choice is kept in
 * this browser. Everything goes through the same speech route, so it works in every browser that can record.
 *
 * @module composables/usePluginChatVoice
 */
import type { Ref } from 'vue'
import { usePluginView } from '~/composables/usePluginView'
import { usePluginsStore } from '~/stores/plugins'
import type { PluginViewRoute } from '~/types/pluginviewroute'
import { VoiceRecorder, voiceInputSupported, voiceToBase64 } from '~/utils/voiceRecorder'

/** What the microphone is doing. */
export enum PluginChatVoiceState {
  /** Waiting for a press. */
  Idle = 'idle',
  /** Recording a message. */
  Recording = 'recording',
  /** The whole message is being turned into text. */
  Transcribing = 'transcribing',
}

/** The browser storage key of the hands-free choice. */
const HANDS_FREE_KEY = 'hostpanel.chat.voice.handsFree'

/** How often the clip so far is turned into text while a message is recorded. */
const LIVE_EVERY_MS = 1200

/**
 * The shortest clip read for the live text. Whisper guesses the language from the clip itself, and on a second of
 * audio it guesses wrong (English heard as Korean), so the first live words wait for a little more speech.
 */
const LIVE_MIN_MS = 2000

/** The pause that ends one phrase while listening for the wake phrase. */
const WAKE_PHRASE_PAUSE_MS = 700

/** The longest phrase heard while listening for the wake phrase. */
const WAKE_PHRASE_MAX_MS = 6000

/**
 * The wake phrase as a recogniser writes it: "Hi/Hey/Hello Sonik" (Sonic, Sonnik, Sanic…) and the Russian and Armenian
 * sound-alikes. The match ends where the phrase ends, so what follows it can be kept.
 */
const WAKE_PATTERN = /(?:\b(?:hi|hey|hay|hai|hello|ok|okay)\b[\s,!.]*(?:so+n+[iy][ck]k?|sanic|sonny?k|sonic)\b|(?:привет|хай|эй|окей)[\s,!.]*(?:сони[кг]\S*)|(?:բարև|հայ)[\s,!.]*սոնիկ\S*)[\s,!.]*/iu

/**
 * Finds the wake phrase in a piece of speech.
 *
 * @param text - What was heard.
 * @returns What was said after the wake phrase ('' when nothing), or null when there is no wake phrase.
 */
export const afterWakePhrase = (text: string): string | null => {
  const match = WAKE_PATTERN.exec(text)
  return match === null ? null : text.slice(match.index + match[0].length).trim()
}

/** The microphone's state and actions. */
export interface PluginChatVoice {
  /** Whether the block has a voice route and the browser can record. */
  available: Ref<boolean>
  /** What the microphone is doing. */
  state: Ref<PluginChatVoiceState>
  /** The sentence of the last failure; empty when there is none. */
  error: Ref<string>
  /** The microphone level while recording or listening, 0..1, for the animation. */
  level: Ref<number>
  /** Whether hands-free can run in this browser. */
  handsFreeSupported: Ref<boolean>
  /** Whether the chat listens for "Hi Sonik". */
  handsFree: Ref<boolean>
  /** Whether the chat is listening for the wake phrase right now. */
  waiting: Ref<boolean>
  /** Starts a recording, or stops one and turns it into text. */
  toggle: () => Promise<void>
  /** Turns listening for "Hi Sonik" on or off. */
  toggleHandsFree: () => void
}

/**
 * Runs the microphone of one chat.
 *
 * @param route - Reads the block's voice route; undefined when the plugin offers none.
 * @param onText - Called with the words heard so far, again and again while recording and once more with the final
 *   text; each call replaces what the previous one put in the field.
 * @param blocked - Whether the chat cannot take a recording now (a reply streams); the wake phrase is ignored then.
 * @param onStart - Called when a message recording starts, so the field can remember what was already written.
 * @returns The microphone's state and actions.
 */
export const usePluginChatVoice = (
  route: () => PluginViewRoute | undefined,
  onText: (text: string) => void,
  blocked: () => boolean = () => false,
  onStart: () => void = () => undefined,
): PluginChatVoice => {
  const { t } = useI18n()
  const store = usePluginsStore()
  const context = usePluginView()

  /** Whether the browser can record; read once mounted, since the server renders without a microphone. */
  const supported = ref(false)
  const available = computed(() => supported.value && route() !== undefined)
  const state = ref<PluginChatVoiceState>(PluginChatVoiceState.Idle)
  const error = ref('')
  const level = ref(0)
  const handsFreeSupported = computed(() => supported.value)
  const handsFree = ref(false)
  const waiting = ref(false)

  /** Records the message. */
  const recorder = new VoiceRecorder()
  /** Records the phrases heard while listening for the wake phrase. */
  const listener = new VoiceRecorder()
  /** The timer that sends the clip so far for the live text. */
  let liveTimer: ReturnType<typeof setInterval> | null = null
  /** Whether a live read is on its way. */
  let liveBusy = false
  /** The number of the current message recording; a live answer of an older one is dropped. */
  let take = 0
  /** Text heard after the wake phrase, put before the message's own words. */
  let lead = ''
  /** Whether the page is gone. */
  let disposed = false

  /**
   * Turns a clip into text through the voice route.
   *
   * @param audio - The clip.
   * @returns The text, '' when nothing was said, or null when the route failed (with `error` set).
   */
  const transcribe = async (audio: Blob): Promise<string | null> => {
    const voice = route()
    if (voice === undefined) {
      return null
    }
    const result = await store.callRoute(context.pluginId, voice, context.values, {
      audio: await voiceToBase64(audio),
      mimeType: audio.type,
    })
    if (!result.ok) {
      error.value = result.error || t('plugins.chatVoiceFailed')
      return null
    }
    const data = result.data
    return data && typeof data === 'object' && 'text' in data ? String((data as { text: unknown }).text ?? '').trim() : ''
  }

  /**
   * The message's words, with what was said after the wake phrase in front.
   *
   * @param text - The words of the recording.
   * @returns The words for the field.
   */
  const withLead = (text: string): string => [lead, text].filter(part => part !== '').join(' ')

  /**
   * Stops the live reads.
   *
   * @returns Nothing.
   */
  const stopLive = (): void => {
    if (liveTimer !== null) {
      clearInterval(liveTimer)
      liveTimer = null
    }
  }

  /**
   * Sends the clip so far for the live text, one read at a time, once the reader has spoken.
   *
   * @returns Nothing.
   */
  const readLive = async (): Promise<void> => {
    if (liveBusy || !recorder.heardSpeech || recorder.elapsedMs < LIVE_MIN_MS) {
      return
    }
    const clip = recorder.snapshot()
    if (clip === null) {
      return
    }
    const current = take
    liveBusy = true
    try {
      const text = await transcribe(clip)
      if (current === take && state.value === PluginChatVoiceState.Recording && text) {
        error.value = ''
        onText(withLead(text))
      }
    } finally {
      liveBusy = false
    }
  }

  /**
   * Stops listening for the wake phrase.
   *
   * @returns Nothing.
   */
  const stopWaiting = (): void => {
    waiting.value = false
    listener.cancel()
  }

  /**
   * Listens for one phrase; when it holds the wake phrase a message recording starts, otherwise it listens again.
   *
   * @returns Nothing.
   */
  const listenForWake = (): void => {
    if (disposed || !handsFree.value || !available.value || state.value !== PluginChatVoiceState.Idle || listener.recording) {
      return
    }
    waiting.value = true
    void listener.start({
      silenceMs: WAKE_PHRASE_PAUSE_MS,
      noSpeechMs: 0,
      maxMs: WAKE_PHRASE_MAX_MS,
      onLevel: (value) => {
        if (state.value === PluginChatVoiceState.Idle) {
          level.value = value
        }
      },
      onEnd: () => {
        void heardPhrase()
      },
    }).catch(() => {
      waiting.value = false
      handsFree.value = false
      error.value = t('plugins.chatVoiceDenied')
    })
  }

  /**
   * Reads the phrase just heard and starts a message on the wake phrase.
   *
   * @returns Nothing.
   */
  const heardPhrase = async (): Promise<void> => {
    const spoke = listener.heardSpeech
    const clip = await listener.stop()
    if (!handsFree.value || disposed) {
      return
    }
    const text = spoke && clip !== null && !blocked() ? await transcribe(clip) : null
    const rest = text ? afterWakePhrase(text) : null
    if (rest !== null && handsFree.value && !blocked() && state.value === PluginChatVoiceState.Idle) {
      waiting.value = false
      await startRecording(rest)
      return
    }
    listenForWake()
  }

  /**
   * Starts a message recording.
   *
   * @param said - What was already said after the wake phrase; '' for a press.
   * @returns Nothing.
   */
  const startRecording = async (said = ''): Promise<void> => {
    error.value = ''
    lead = said
    take += 1
    try {
      await recorder.start({
        onLevel: (value) => {
          level.value = value
        },
        onEnd: () => {
          void finish()
        },
      })
      state.value = PluginChatVoiceState.Recording
      onStart()
      if (lead !== '') {
        onText(lead)
      }
      liveTimer = setInterval(() => {
        void readLive()
      }, LIVE_EVERY_MS)
    } catch {
      error.value = t('plugins.chatVoiceDenied')
      listenForWake()
    }
  }

  /**
   * Stops the recording and turns the whole clip into text, which replaces the live words.
   *
   * @returns Nothing.
   */
  const finish = async (): Promise<void> => {
    if (state.value !== PluginChatVoiceState.Recording) {
      return
    }
    state.value = PluginChatVoiceState.Transcribing
    stopLive()
    const spoke = recorder.heardSpeech
    take += 1
    try {
      const audio = await recorder.stop()
      if (audio === null || (!spoke && lead === '')) {
        error.value = t('plugins.chatVoiceEmpty')
        return
      }
      const text = spoke ? await transcribe(audio) : ''
      if (text === null) {
        return
      }
      const words = withLead(text)
      if (words === '') {
        error.value = t('plugins.chatVoiceEmpty')
      } else {
        error.value = ''
        onText(words)
      }
    } finally {
      lead = ''
      state.value = PluginChatVoiceState.Idle
      listenForWake()
    }
  }

  /**
   * Starts a recording, or stops one and turns it into text.
   *
   * @returns Nothing.
   */
  const toggle = async (): Promise<void> => {
    if (state.value === PluginChatVoiceState.Recording) {
      await finish()
      return
    }
    if (state.value !== PluginChatVoiceState.Idle) {
      return
    }
    stopWaiting()
    await startRecording()
  }

  /**
   * Turns listening for "Hi Sonik" on or off and remembers the choice in this browser.
   *
   * @returns Nothing.
   */
  const toggleHandsFree = (): void => {
    handsFree.value = !handsFree.value
    try {
      localStorage.setItem(HANDS_FREE_KEY, handsFree.value ? '1' : '0')
    } catch {
      // Storage refused (private mode): the choice lasts for this page only.
    }
    if (handsFree.value) {
      error.value = ''
      listenForWake()
    } else {
      stopWaiting()
      level.value = 0
    }
  }

  onMounted(() => {
    supported.value = voiceInputSupported()
    try {
      handsFree.value = supported.value && localStorage.getItem(HANDS_FREE_KEY) === '1'
    } catch {
      handsFree.value = false
    }
    listenForWake()
  })
  // The voice route may arrive after the mount, with the view.
  watch(available, () => {
    listenForWake()
  })
  onBeforeUnmount(() => {
    disposed = true
    stopLive()
    stopWaiting()
    recorder.cancel()
  })

  return { available, state, error, level, handsFreeSupported, handsFree, waiting, toggle, toggleHandsFree }
}
