import type { ExternalCallbackResult } from '~/types/externalcallbackresult'

/**
 * Asks the backend to complete an external round trip; the route owns this call, so it reaches the C# API through `internalApiCall`.
 *
 * @param bindingToken - The token of the binding cookie, or null when the browser sent none.
 * @returns How the round trip ended.
 */
export type ExternalCompleteCall = (bindingToken: string | null) => Promise<ExternalCallbackResult>
