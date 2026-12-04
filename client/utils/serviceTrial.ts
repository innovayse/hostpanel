/**
 * What the portal shows and offers for a service's free trial.
 *
 * @module utils/serviceTrial
 */

import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'
import { TrialStatus } from '~/types/trialstatus'

/**
 * Whether the service has a trial worth showing: running, or ended and waiting for its first payment.
 *
 * @param service - The service.
 * @returns True for those two states.
 */
export const isTrialShown = (service: ClientService): boolean =>
  service.trialStatus === TrialStatus.Active || service.trialStatus === TrialStatus.AwaitingPayment

/**
 * Whether the client may end the trial early and start paying: the trial runs and the service is set up.
 *
 * @param service - The service.
 * @returns True when both hold; the backend checks again.
 */
export const canUpgradeTrial = (service: ClientService): boolean =>
  service.trialStatus === TrialStatus.Active && service.status === ServiceStatus.Active
