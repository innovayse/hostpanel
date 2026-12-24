/**
 * Unit tests for ClientLayoutCommandPalette: it loads the records on first open and lists the permitted ones.
 *
 * @module tests/components/client/layout/CommandPalette.test
 */
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { mountClient } from '~/tests/helpers/mountClient'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import CommandPalette from '~/components/client/layout/CommandPalette.vue'
import { useClientStore } from '~/stores/client'

describe('ClientLayoutCommandPalette', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  it('loads the records on the first open only and lists a service by its domain', async () => {
    const pinia = createPinia()
    setActivePinia(pinia)
    const store = useClientStore()
    const fetchServices = vi.spyOn(store, 'fetchServices').mockResolvedValue(undefined as never)
    vi.spyOn(store, 'fetchDomains').mockResolvedValue(undefined as never)
    vi.spyOn(store, 'fetchInvoices').mockResolvedValue(undefined as never)
    vi.spyOn(store, 'fetchTickets').mockResolvedValue(undefined as never)
    store.services = [{ id: 3, productName: 'Hosting Pro', domain: 'shop.example.com' }] as never

    const wrapper = mountClient(CommandPalette, { props: { modelValue: false, items: [] }, pinia, attachToBody: true })
    expect(fetchServices).not.toHaveBeenCalled()

    await wrapper.setProps({ modelValue: true })
    await wrapper.setProps({ modelValue: false })
    await wrapper.setProps({ modelValue: true })

    expect(fetchServices).toHaveBeenCalledTimes(1)
    await nextTick()
    expect(`${document.body.innerHTML}${wrapper.html()}`).toContain('shop.example.com')
    wrapper.unmount()
  })

  it('retries the load on the next open when a fetch failed', async () => {
    const pinia = createPinia()
    setActivePinia(pinia)
    const store = useClientStore()
    const fetchServices = vi.spyOn(store, 'fetchServices').mockRejectedValueOnce(new Error('down')).mockResolvedValue(undefined as never)
    vi.spyOn(store, 'fetchDomains').mockResolvedValue(undefined as never)
    vi.spyOn(store, 'fetchInvoices').mockResolvedValue(undefined as never)
    vi.spyOn(store, 'fetchTickets').mockResolvedValue(undefined as never)

    const wrapper = mountClient(CommandPalette, { props: { modelValue: false, items: [] }, pinia, attachToBody: true })
    await wrapper.setProps({ modelValue: true })
    await flushPromises()
    await wrapper.setProps({ modelValue: false })
    await wrapper.setProps({ modelValue: true })
    await flushPromises()
    expect(fetchServices).toHaveBeenCalledTimes(2)

    await wrapper.setProps({ modelValue: false })
    await wrapper.setProps({ modelValue: true })
    await flushPromises()
    expect(fetchServices).toHaveBeenCalledTimes(2)
    wrapper.unmount()
  })

  it('shows a loading line instead of the empty state while the records load', async () => {
    const pinia = createPinia()
    setActivePinia(pinia)
    const store = useClientStore()
    vi.spyOn(store, 'fetchServices').mockReturnValue(new Promise(() => { }) as never)
    vi.spyOn(store, 'fetchDomains').mockResolvedValue(undefined as never)
    vi.spyOn(store, 'fetchInvoices').mockResolvedValue(undefined as never)
    vi.spyOn(store, 'fetchTickets').mockResolvedValue(undefined as never)

    const wrapper = mountClient(CommandPalette, { props: { modelValue: true, items: [] }, pinia, attachToBody: true })
    await flushPromises()
    const input = document.body.querySelector('input') as HTMLInputElement
    input.value = 'zzzzqq'
    input.dispatchEvent(new Event('input'))
    await flushPromises()

    const html = `${document.body.innerHTML}${wrapper.html()}`
    expect(html).toContain('rdShell.search.loading')
    expect(html).not.toContain('rdShell.search.empty')
    wrapper.unmount()
  })
})
