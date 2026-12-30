/**
 * Addresses of a hosting service's webmail and website, and the one rule
 * for offering a client the control panel sign-in.
 *
 * The service card, header, quick actions and sidebar all show the same sign-in entry, so they all
 * ask {@link canSignInToControlPanel} instead of each writing the condition inline.
 *
 * @module utils/controlPanel
 */

import { HTTPS_PREFIX } from '~/constants/urlScheme'
import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'

/**
 * Address of a service's website.
 *
 * @param domain - The service's domain name.
 * @returns The secure address of the site.
 */
export const websiteUrl = (domain: string): string => `${HTTPS_PREFIX}${domain}`

/**
 * Whether a service has a hosting account on its server to act on. A plugin's offer never has one.
 *
 * A terminated service keeps its server for the record but its account is gone, so the webmail
 * link, the password panel and the SSH panel are not offered for it. A suspended service still has
 * its account. The API refuses the requests too; this only decides what to show.
 *
 * @param service - The service; its status and whether it is a plugin's offer are read.
 * @returns False for a terminated service and for a plugin's offer, true otherwise.
 */
export const hasLiveHostingAccount = (service: Pick<ClientService, 'status' | 'isPluginOffer'>): boolean => {
  return !service.isPluginOffer && service.status !== ServiceStatus.Terminated
}

/**
 * Address of the service's webmail. Panels serve it at different places, so it is the one the operator set on the server
 * and is never guessed from the host name.
 *
 * @param service - The service, only its status and assigned server are read.
 * @returns The address, or undefined without one or without a live account, when no link is shown.
 */
export const webmailUrl = (service: Pick<ClientService, 'status' | 'server' | 'isPluginOffer'>): string | undefined => {
  return hasLiveHostingAccount(service) ? service.server?.webmailAddress ?? undefined : undefined
}

/**
 * Whether the control panel sign-in is offered for a service.
 *
 * It needs an active service (the panel is not reachable on a pending, suspended or terminated
 * one), a known server to sign in to, and a person allowed single sign-on. The API enforces the
 * permission on the request, so this only decides what to show.
 *
 * @param service - The service, only its status and assigned server are read.
 * @param mayUseSingleSignOn - Whether the signed-in person holds `Permission.AllowSingleSignOn`.
 * @returns True when the sign-in entry should be shown.
 */
export const canSignInToControlPanel = (
  service: Pick<ClientService, 'status' | 'server' | 'isPluginOffer'>,
  mayUseSingleSignOn: boolean
): boolean => {
  return !service.isPluginOffer && Boolean(service.server) && service.status === ServiceStatus.Active && mayUseSingleSignOn
}
