/**
 * What `POST /api/portal/client/services/trial` takes, mirroring the backend's `StartMyTrialCommand`.
 *
 * @module types/trialstartrequest
 */

/** A request to start a free trial. */
export interface TrialStartRequest {
  /** The product to try. */
  productId: number
  /** Where a virtual server is created, for a product that lets the client choose. */
  locationId?: string
  /** The SSH public key a virtual server is created with, for a platform that needs one. */
  sshPublicKey?: string
}
