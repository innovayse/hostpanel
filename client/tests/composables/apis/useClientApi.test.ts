/**
 * Tests for `composables/apis/useClientApi.ts`.
 *
 * Each endpoint function is called for real through `apiFetch` against a stub server, and the
 * test asserts on the path, verb, query and body that arrived and on how the reply was typed.
 *
 * @module tests/composables/apis/useClientApi.test
 */

import { afterEach, describe, expect, it } from 'vitest'
import { expectLastRequest, startTransport } from '../../helpers/stubTransport'
import type { ExpectedRequest } from '../../helpers/stubTransport'
import type { StubServer } from '../../helpers/stubServer'
import { useClientApi } from '~/composables/apis/useClientApi'
import { makeContactInput } from '~/tests/helpers/accountContact'
import { CancellationType } from '~/types/cancellationtype'
import { HttpMethod } from '~/types/httpmethod'
import { NotificationAddressKind } from '~/types/notificationaddresskind'
import { InvitePermissionMode } from '~/types/invitepermissionmode'
import { VirtualServerAction } from '~/types/virtualserver'

/** The stub started by the current test. */
let stub: StubServer | undefined

afterEach(async () => {
  await stub?.close()
  stub = undefined
})

/** The api surface under test. */
const api = useClientApi()

/** Every endpoint function with the request it must send. */
const rows: ExpectedRequest[] = [
  { name: 'fetchMe reads the profile', call: () => api.fetchMe(), method: HttpMethod.Get, url: '/api/portal/client/me' },
  { name: 'fetchMeOnce reads the profile as a plain record', call: () => api.fetchMeOnce(), method: HttpMethod.Get, url: '/api/portal/client/me' },
  { name: 'updateMe patches the profile', call: () => api.updateMe({ firstName: 'Ada' }), method: HttpMethod.Patch, url: '/api/portal/client/me', body: { firstName: 'Ada' } },
  { name: 'fetchNotificationConsents reads the consents', call: () => api.fetchNotificationConsents(), method: HttpMethod.Get, url: '/api/portal/client/notification-consents' },
  { name: 'updateNotificationConsent puts the kind and the choice', call: () => api.updateNotificationConsent({ addressKind: NotificationAddressKind.Phone, granted: true }), method: HttpMethod.Put, url: '/api/portal/client/notification-consents', body: { addressKind: 'Phone', granted: true } },
  { name: 'startEmailChange posts the new address and the password', call: () => api.startEmailChange({ newEmail: 'n@b.c', currentPassword: 'pw' }), method: HttpMethod.Post, url: '/api/portal/client/email-change', body: { newEmail: 'n@b.c', currentPassword: 'pw' } },
  { name: 'confirmEmailChange posts the address and the token', call: () => api.confirmEmailChange('n@b.c', 'tok'), method: HttpMethod.Post, url: '/api/portal/client/email-change/confirm', body: { email: 'n@b.c', token: 'tok' } },
  { name: 'fetchServices reads the list', call: () => api.fetchServices(), method: HttpMethod.Get, url: '/api/portal/client/services' },
  { name: 'fetchInvoices reads the list', call: () => api.fetchInvoices(), method: HttpMethod.Get, url: '/api/portal/client/invoices' },
  { name: 'fetchDomains reads the list', call: () => api.fetchDomains(), method: HttpMethod.Get, url: '/api/portal/client/domains' },
  { name: 'fetchTickets reads the list', call: () => api.fetchTickets(), method: HttpMethod.Get, url: '/api/portal/client/tickets' },
  { name: 'fetchUsers reads the team', call: () => api.fetchUsers(), method: HttpMethod.Get, url: '/api/portal/client/users' },
  { name: 'inviteUser posts the invitation', call: () => api.inviteUser({ email: 'a@b.c', firstName: 'A', lastName: 'B', permissionMode: InvitePermissionMode.All, permissions: [] }), method: HttpMethod.Post, url: '/api/portal/client/users/invite', body: { email: 'a@b.c', firstName: 'A', lastName: 'B', permissionMode: InvitePermissionMode.All, permissions: [] } },
  { name: 'removeUser deletes by id', call: () => api.removeUser('u1'), method: HttpMethod.Delete, url: '/api/portal/client/users/u1' },
  { name: 'fetchInvitations reads the pending ones', call: () => api.fetchInvitations(), method: HttpMethod.Get, url: '/api/portal/client/users/invitations' },
  { name: 'resendInvitation posts by id', call: () => api.resendInvitation(4), method: HttpMethod.Post, url: '/api/portal/client/users/invitations/4/resend' },
  { name: 'cancelInvitation deletes by id', call: () => api.cancelInvitation(4), method: HttpMethod.Delete, url: '/api/portal/client/users/invitations/4' },
  { name: 'fetchContacts reads the list', call: () => api.fetchContacts(), method: HttpMethod.Get, url: '/api/portal/client/contacts' },
  { name: 'createContact posts the contact', call: () => api.createContact(makeContactInput({ firstName: 'A' })), method: HttpMethod.Post, url: '/api/portal/client/contacts', body: makeContactInput({ firstName: 'A' }) },
  { name: 'updateContact puts by id', call: () => api.updateContact(3, makeContactInput({ firstName: 'B' })), method: HttpMethod.Put, url: '/api/portal/client/contacts/3', body: makeContactInput({ firstName: 'B' }) },
  { name: 'removeContact deletes by id', call: () => api.removeContact(3), method: HttpMethod.Delete, url: '/api/portal/client/contacts/3' },
  { name: 'fetchEmails reads the list', call: () => api.fetchEmails(), method: HttpMethod.Get, url: '/api/portal/client/emails' },
  { name: 'fetchEmail reads one message', call: () => api.fetchEmail('5'), method: HttpMethod.Get, url: '/api/portal/client/emails/5' },
  { name: 'fetchService reads one service', call: () => api.fetchService('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9' },
  { name: 'fetchHostingInfo reads the sub-resource', call: () => api.fetchHostingInfo('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/hosting-info' },
  { name: 'fetchCancellationStatus reads the sub-resource', call: () => api.fetchCancellationStatus('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/cancellation-status' },
  { name: 'fetchServiceInvoices reads the service invoices', call: () => api.fetchServiceInvoices('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/invoices' },
  { name: 'changeServicePassword posts the password', call: () => api.changeServicePassword('9', 'longenough'), method: HttpMethod.Post, url: '/api/portal/client/services/9/change-password', body: { password: 'longenough' } },
  { name: 'cancelService posts the type as a member name', call: () => api.cancelService('9', { type: CancellationType.EndOfBillingPeriod, reason: 'moving' }), method: HttpMethod.Post, url: '/api/portal/client/services/9/cancel', body: { type: 'EndOfBillingPeriod', reason: 'moving' } },
  { name: 'startTrial posts the product and the choices', call: () => api.startTrial({ productId: 3, locationId: 'fra' }), method: HttpMethod.Post, url: '/api/portal/client/services/trial', body: { productId: 3, locationId: 'fra' } },
  { name: 'upgradeTrial posts with no body', call: () => api.upgradeTrial('9'), method: HttpMethod.Post, url: '/api/portal/client/services/9/upgrade-trial' },
  { name: 'fetchPlanChangeOptions reads the sub-resource', call: () => api.fetchPlanChangeOptions('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/plan-change-options' },
  { name: 'fetchServiceLocations reads the sub-resource', call: () => api.fetchServiceLocations('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/locations' },
  { name: 'requestPlanChange posts the target product', call: () => api.requestPlanChange('9', 12), method: HttpMethod.Post, url: '/api/portal/client/services/9/plan-change', body: { toProductId: 12 } },
  { name: 'fetchPanelSsoUrl reads the sign-in address', call: () => api.fetchPanelSsoUrl('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/panel-sso' },
  { name: 'fetchPanelLoginDetails reads how to sign in by hand', call: () => api.fetchPanelLoginDetails('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/panel-login' },
  { name: 'setUpService posts the setup answers', call: () => api.setUpService('9', { domain: 'a.com' }), method: HttpMethod.Post, url: '/api/portal/client/services/9/setup', body: { domain: 'a.com' } },
  { name: 'fetchServerCapabilities reads what the virtual server allows', call: () => api.fetchServerCapabilities('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/server/capabilities' },
  { name: 'fetchServerUsage reads the live reading', call: () => api.fetchServerUsage('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/server/usage' },
  { name: 'fetchServerImages reads the rebuild images', call: () => api.fetchServerImages('9'), method: HttpMethod.Get, url: '/api/portal/client/services/9/server/images' },
  { name: 'runServerPowerAction posts a start with no body', call: () => api.runServerPowerAction('9', VirtualServerAction.Start), method: HttpMethod.Post, url: '/api/portal/client/services/9/server/start' },
  { name: 'runServerPowerAction posts a stop with no body', call: () => api.runServerPowerAction('9', VirtualServerAction.Stop), method: HttpMethod.Post, url: '/api/portal/client/services/9/server/stop' },
  { name: 'runServerPowerAction posts a reboot with no body', call: () => api.runServerPowerAction('9', VirtualServerAction.Reboot), method: HttpMethod.Post, url: '/api/portal/client/services/9/server/reboot' },
  { name: 'runServerPowerAction posts a force power off with no body', call: () => api.runServerPowerAction('9', VirtualServerAction.ForcePowerOff), method: HttpMethod.Post, url: '/api/portal/client/services/9/server/force-power-off' },
  { name: 'rebuildServer posts the image id', call: () => api.rebuildServer('9', 'img-1'), method: HttpMethod.Post, url: '/api/portal/client/services/9/server/rebuild', body: { imageId: 'img-1' } },
  { name: 'resetServerRootPassword posts with no body', call: () => api.resetServerRootPassword('9'), method: HttpMethod.Post, url: '/api/portal/client/services/9/server/root-password' },
  { name: 'openServerConsole posts with no body', call: () => api.openServerConsole('9'), method: HttpMethod.Post, url: '/api/portal/client/services/9/server/console' },
]

describe('useClientApi', () => {
  it.each(rows)('$name', async (row) => {
    stub = await startTransport()

    await row.call()

    expectLastRequest(stub, row)
  })

  it('panelPluginIconPath is the portal route of the plugin icon, with the id and the version encoded', () => {
    expect(api.panelPluginIconPath('acme-panel', '1.2.0')).toBe('/api/portal/client/plugins/acme-panel/icon?v=1.2.0')
    expect(api.panelPluginIconPath('a/b', '1.0.0+5')).toBe('/api/portal/client/plugins/a%2Fb/icon?v=1.0.0%2B5')
  })
})
