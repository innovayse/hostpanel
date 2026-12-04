/**
 * Unit tests for StatusIncidentCard: the headline, the state, the period of an open and a resolved incident, and the
 * timeline of updates, whose messages are rendered as text and never as HTML.
 */
import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import StatusIncidentCard from '~/components/status/StatusIncidentCard.vue'
import { StatusIncidentState } from '~/types/statuspage'
import type { StatusIncident } from '~/types/statuspage'

/**
 * Builds an open incident with one update.
 *
 * @param overrides - Members that differ from the open incident.
 * @returns The incident.
 */
const incident = (overrides: Partial<StatusIncident> = {}): StatusIncident => ({
  id: 7,
  title: 'Mail delays',
  state: StatusIncidentState.Identified,
  startedAt: '2026-12-01T10:00:00Z',
  resolvedAt: null,
  updates: [{ id: 70, message: 'Queue is draining.', state: StatusIncidentState.Identified, createdAt: '2026-12-01T10:30:00Z' }],
  ...overrides
})

describe('StatusIncidentCard', () => {
  it('shows the headline and the state', () => {
    const wrapper = mountClient(StatusIncidentCard, { props: { incident: incident() } })

    expect(wrapper.text()).toContain('Mail delays')
    expect(wrapper.find('[data-testid="status-incident-7-state"]').text()).toBe('status.incidentState.Identified')
  })

  it('says since when an incident is still open', () => {
    const wrapper = mountClient(StatusIncidentCard, { props: { incident: incident() } })

    expect(wrapper.text()).toContain('status.since')
    expect(wrapper.text()).not.toContain('status.period')
  })

  it('says from when to when a resolved incident ran', () => {
    const wrapper = mountClient(StatusIncidentCard, { props: { incident: incident({ resolvedAt: '2026-12-01T11:00:00Z', state: StatusIncidentState.Resolved }) } })

    expect(wrapper.text()).toContain('status.period')
    expect(wrapper.text()).not.toContain('status.since')
  })

  it('lists every update with its state and message', () => {
    const wrapper = mountClient(StatusIncidentCard, {
      props: {
        incident: incident({
          updates: [
            { id: 71, message: 'Fixed.', state: StatusIncidentState.Resolved, createdAt: '2026-12-01T11:00:00Z' },
            { id: 70, message: 'Queue is draining.', state: StatusIncidentState.Identified, createdAt: '2026-12-01T10:30:00Z' }
          ]
        })
      }
    })

    expect(wrapper.findAll('[data-testid^="status-incident-update-"]')).toHaveLength(2)
    expect(wrapper.find('[data-testid="status-incident-update-71"]').text()).toContain('status.incidentState.Resolved')
    expect(wrapper.find('[data-testid="status-incident-update-71"]').text()).toContain('Fixed.')
  })

  it('renders a message as text, never as HTML', () => {
    const wrapper = mountClient(StatusIncidentCard, {
      props: { incident: incident({ updates: [{ id: 1, message: '<b>bold</b>', state: StatusIncidentState.Monitoring, createdAt: '2026-12-01T10:30:00Z' }] }) }
    })

    expect(wrapper.find('[data-testid="status-incident-update-1"]').text()).toContain('<b>bold</b>')
    expect(wrapper.find('[data-testid="status-incident-update-1"] b').exists()).toBe(false)
  })
})
