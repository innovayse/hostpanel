/**
 * Records spoken messages in the browser for the microphone of a plugin chat. A recording goes to the plugin's `voice`
 * route as one clip (or as a snapshot of the clip so far, for the live text); nothing is streamed or kept.
 *
 * The recorder measures the microphone level as it records: the page draws it, and the recording stops by itself once
 * the reader has been quiet for a while after speaking. What counts as speech is measured against the room: the first
 * half second sets the noise floor, so a noisy room does not keep a recording open.
 *
 * @module utils/voiceRecorder
 */

/** The containers the recorder tries, best first; the speech service reads all of them. */
const PREFERRED_TYPES = ['audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus', 'audio/mp4'] as const

/** The longest recording, so a forgotten microphone does not record forever. */
export const VOICE_MAX_MS = 2 * 60 * 1000

/** How long the reader may stay silent after speaking before a message recording stops by itself. */
export const VOICE_SILENCE_MS = 3000

/** How long a message recording waits for the first word before it stops by itself. */
export const VOICE_NO_SPEECH_MS = 8000

/** How often the microphone level is measured, in milliseconds. */
const LEVEL_TICK_MS = 100

/** How long the room is measured at the start, to learn its noise floor. */
const CALIBRATE_MS = 500

/** The lowest level that counts as speech, whatever the room (0..1, root mean square of the signal). */
const MIN_SPEECH_LEVEL = 0.015

/** How far above the room's noise floor a level must be to count as speech. */
const SPEECH_OVER_FLOOR = 2.5

/**
 * Whether this browser can record a voice message.
 *
 * @returns True when the microphone and MediaRecorder are available.
 */
export const voiceInputSupported = (): boolean => {
  return typeof window !== 'undefined'
    && typeof window.MediaRecorder !== 'undefined'
    && typeof navigator !== 'undefined'
    && typeof navigator.mediaDevices?.getUserMedia === 'function'
}

/**
 * The container this browser records in.
 *
 * @returns The MIME type, or '' to let the browser pick.
 */
const pickType = (): string => {
  return PREFERRED_TYPES.find(type => MediaRecorder.isTypeSupported(type)) ?? ''
}

/**
 * A recording as base64, the form a plugin route takes it in.
 *
 * @param audio - The recording.
 * @returns Its bytes as base64, without a data-URL prefix.
 */
export const voiceToBase64 = async (audio: Blob): Promise<string> => {
  const bytes = new Uint8Array(await audio.arrayBuffer())
  let binary = ''
  // In slices: spreading a whole clip into one call overflows the argument limit.
  for (let index = 0; index < bytes.length; index += 0x8000) {
    binary += String.fromCharCode(...bytes.subarray(index, index + 0x8000))
  }
  return btoa(binary)
}

/** How one recording behaves and what it reports. */
export interface VoiceRecordingOptions {
  /** Quiet time after speech that ends the recording; default {@link VOICE_SILENCE_MS}. */
  silenceMs?: number
  /** Time without any speech that ends the recording; default {@link VOICE_NO_SPEECH_MS}, 0 for never. */
  noSpeechMs?: number
  /** The longest recording; default {@link VOICE_MAX_MS}. */
  maxMs?: number
  /** Called once when the recording should end: the reader went quiet, never spoke, or the limit was reached. */
  onEnd?: (reason: VoiceEndReason) => void
  /** Called with the microphone level, 0..1, every {@link LEVEL_TICK_MS}, so the page can draw it. */
  onLevel?: (level: number) => void
  /** Called the first time speech is heard. */
  onSpeech?: () => void
}

/** Why a recording asked to end. */
export enum VoiceEndReason {
  /** The reader spoke, then stayed quiet. */
  Silence = 'silence',
  /** The reader never spoke. */
  NoSpeech = 'noSpeech',
  /** The recording reached its longest length. */
  Limit = 'limit',
}

/** One recording at a time: start, then stop for the audio or cancel to drop it. */
export class VoiceRecorder {
  /** The recorder of the recording in progress, or null. */
  private recorder: MediaRecorder | null = null
  /** The microphone stream, released when the recording ends. */
  private stream: MediaStream | null = null
  /** The recorded pieces. */
  private chunks: Blob[] = []
  /** Measures the microphone level. */
  private audio: AudioContext | null = null
  /** The timer that reads the level. */
  private levelTimer: ReturnType<typeof setInterval> | null = null
  /** The options of the recording in progress. */
  private options: VoiceRecordingOptions = {}
  /** Whether speech was heard in this recording. */
  private heard = false
  /** When the recording in progress started. */
  private startedAt = 0
  /** Whether a start waits for the microphone; a second start meanwhile does nothing. */
  private starting = false
  /** Counts the recordings started and dropped; a start whose number moved while it waited for the microphone gives up. */
  private generation = 0

  /** Whether a recording is running or about to. */
  public get recording(): boolean {
    return this.recorder !== null || this.starting
  }

  /** Whether speech was heard in the recording in progress. */
  public get heardSpeech(): boolean {
    return this.heard
  }

  /** How long the recording in progress has run, in milliseconds; 0 when none runs. */
  public get elapsedMs(): number {
    return this.recorder === null ? 0 : Date.now() - this.startedAt
  }

  /**
   * Asks for the microphone and starts recording; rejects when the reader refuses it.
   *
   * @param options - How the recording behaves and what it reports.
   * @returns Resolves once recording started.
   */
  public async start(options: VoiceRecordingOptions = {}): Promise<void> {
    // One recording at a time. Two starts racing for the microphone gave two recorders writing into one clip: the clip
    // then began mid-stream, without its file header, and the speech service could not read it.
    if (this.recorder !== null || this.starting) {
      return
    }
    this.starting = true
    const generation = ++this.generation
    let stream: MediaStream
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true } })
    } finally {
      this.starting = false
    }
    if (generation !== this.generation) {
      // Cancelled while the browser handed out the microphone.
      for (const track of stream.getTracks()) {
        track.stop()
      }
      return
    }
    const type = pickType()
    const recorder = type === '' ? new MediaRecorder(stream) : new MediaRecorder(stream, { mimeType: type })
    // This recording's own pieces: a stopped recorder's last piece, which arrives later, can never land in the next clip.
    const chunks: Blob[] = []
    this.chunks = chunks
    this.heard = false
    this.options = options
    recorder.addEventListener('dataavailable', (event) => {
      if (event.data.size > 0) {
        chunks.push(event.data)
      }
    })
    this.stream = stream
    this.recorder = recorder
    this.startedAt = Date.now()
    recorder.start(250)
    this.watchLevel(stream)
  }

  /**
   * The clip recorded so far, without stopping: the pieces from the start, which play as one file.
   *
   * @returns The clip, or null when nothing was recorded yet.
   */
  public snapshot(): Blob | null {
    const recorder = this.recorder
    if (recorder === null || this.chunks.length === 0) {
      return null
    }
    return new Blob(this.chunks, { type: recorder.mimeType || this.chunks[0]?.type || 'audio/webm' })
  }

  /**
   * Stops recording.
   *
   * @returns The recording, or null when nothing was recorded.
   */
  public async stop(): Promise<Blob | null> {
    const recorder = this.recorder
    if (recorder === null) {
      return null
    }
    const stopped = new Promise<void>((resolve) => {
      recorder.addEventListener('stop', () => {
        resolve()
      }, { once: true })
    })
    if (recorder.state !== 'inactive') {
      recorder.stop()
      await stopped
    }
    const chunks = this.chunks
    const type = recorder.mimeType || chunks[0]?.type || 'audio/webm'
    const audio = chunks.length === 0 ? null : new Blob(chunks, { type })
    this.release()
    return audio !== null && audio.size > 0 ? audio : null
  }

  /**
   * Drops the recording in progress and releases the microphone.
   *
   * @returns Nothing.
   */
  public cancel(): void {
    this.generation += 1
    if (this.recorder !== null && this.recorder.state !== 'inactive') {
      this.recorder.stop()
    }
    this.release()
  }

  /**
   * Measures the microphone level while recording: hands it to `onLevel`, and calls `onEnd` once when the reader has
   * been quiet for `silenceMs` after speaking, has not spoken within `noSpeechMs`, or the recording reached `maxMs`.
   * The first {@link CALIBRATE_MS} set the room's noise floor. A browser without Web Audio only gets the length limit.
   *
   * @param stream - The microphone stream.
   * @returns Nothing.
   */
  private watchLevel(stream: MediaStream): void {
    const silenceMs = this.options.silenceMs ?? VOICE_SILENCE_MS
    const noSpeechMs = this.options.noSpeechMs ?? VOICE_NO_SPEECH_MS
    const maxMs = this.options.maxMs ?? VOICE_MAX_MS
    const startedAt = Date.now()
    let lastSpeechAt = startedAt
    let ended = false
    let floor = Number.POSITIVE_INFINITY
    const end = (reason: VoiceEndReason): void => {
      if (!ended) {
        ended = true
        this.options.onEnd?.(reason)
      }
    }

    const analyser = typeof window.AudioContext === 'undefined' ? null : this.openAnalyser(stream)
    const samples = new Float32Array(analyser?.fftSize ?? 0)
    this.levelTimer = setInterval(() => {
      const now = Date.now()
      if (now - startedAt >= maxMs) {
        end(VoiceEndReason.Limit)
        return
      }
      if (analyser === null) {
        return
      }
      analyser.getFloatTimeDomainData(samples)
      let sum = 0
      for (const sample of samples) {
        sum += sample * sample
      }
      const level = Math.sqrt(sum / samples.length)
      this.options.onLevel?.(Math.min(1, level * 10))
      if (now - startedAt < CALIBRATE_MS) {
        floor = Math.min(floor, level)
        return
      }
      // The floor follows the room down at once and up slowly, so speech never raises it much.
      floor = level < floor ? level : floor * 0.995 + level * 0.005
      if (level > Math.max(MIN_SPEECH_LEVEL, floor * SPEECH_OVER_FLOOR)) {
        if (!this.heard) {
          this.heard = true
          this.options.onSpeech?.()
        }
        lastSpeechAt = now
      }
      if (this.heard && now - lastSpeechAt >= silenceMs) {
        end(VoiceEndReason.Silence)
      } else if (!this.heard && noSpeechMs > 0 && now - startedAt >= noSpeechMs) {
        end(VoiceEndReason.NoSpeech)
      }
    }, LEVEL_TICK_MS)
  }

  /**
   * Connects the stream to an analyser that reads its level.
   *
   * @param stream - The microphone stream.
   * @returns The analyser.
   */
  private openAnalyser(stream: MediaStream): AnalyserNode {
    const audio = new AudioContext()
    const analyser = audio.createAnalyser()
    analyser.fftSize = 1024
    audio.createMediaStreamSource(stream).connect(analyser)
    this.audio = audio
    return analyser
  }

  /**
   * Releases the microphone and forgets the recording.
   *
   * @returns Nothing.
   */
  private release(): void {
    if (this.levelTimer !== null) {
      clearInterval(this.levelTimer)
      this.levelTimer = null
    }
    void this.audio?.close()
    this.audio = null
    this.options.onLevel?.(0)
    this.options = {}
    for (const track of this.stream?.getTracks() ?? []) {
      track.stop()
    }
    this.stream = null
    this.recorder = null
    this.chunks = []
  }
}
