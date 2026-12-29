/**
 * Tests for the domain contacts an order is sent with: the owner for every role, named people, and no contacts at all.
 *
 * @module tests/utils/orderDomainContacts.test
 */

import { describe, expect, it } from 'vitest'
import { DomainRolesChoice } from '~/types/domainroleschoice'
import { emptyDomainRolesSelection, orderDomainContacts } from '~/utils/orderDomainContacts'

/** The account owner. */
const OWNER = { firstName: 'Ada', lastName: 'Lovelace', phone: '+37411223344', email: 'ada@example.test' }

/** A person named for a role who agreed to be shared. */
const GRACE = {
  firstName: 'Grace', lastName: 'Hopper', phone: '+15550100', email: 'grace@example.test', shareWithRegistry: true, publishInWhois: false,
}

/** The owner as a contact who agreed to nothing. */
const OWNER_CONTACT = { ...OWNER, shareWithRegistry: false, publishInWhois: false }

describe('orderDomainContacts', () => {
  it('names the owner for every role, with nothing agreed to', () => {
    expect(orderDomainContacts(emptyDomainRolesSelection(), OWNER))
      .toEqual({ administrative: OWNER_CONTACT, technical: OWNER_CONTACT, financial: OWNER_CONTACT })
  })

  it('names nobody when a detail of the owner is unknown', () => {
    expect(orderDomainContacts(emptyDomainRolesSelection(), { ...OWNER, phone: '' })).toBeUndefined()
  })

  it('sends the named person and the owner for a role left alone', () => {
    expect(orderDomainContacts({ choice: DomainRolesChoice.Named, named: { technical: GRACE } }, OWNER))
      .toEqual({ administrative: OWNER_CONTACT, technical: GRACE, financial: OWNER_CONTACT })
  })

  it('drops what was typed when the reader goes back to the owner', () => {
    expect(orderDomainContacts({ choice: DomainRolesChoice.Owner, named: { technical: GRACE } }, OWNER)?.technical)
      .toEqual(OWNER_CONTACT)
  })
})
