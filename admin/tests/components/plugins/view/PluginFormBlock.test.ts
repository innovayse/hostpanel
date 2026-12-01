/**
 * Unit tests for PluginFormBlock: every field kind carries a placeholder, the body is sent typed, a
 * refusal shows the API's field sentences, and a success shows the plugin's sentence and resets the fields, and a submit with a confirm
 * question asks first and sends the body as it was at submit time.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { PluginBlockKind, PluginFieldType } from '@/types/pluginview'
import type { PluginFormBlock } from '@/types/pluginview'
import { invalid, json } from '../../../helpers/fetch'
import { requestsOf } from '../../../helpers/routes'
import { ext, mountPluginView } from '../../../helpers/pluginView'

afterEach(() => {
  vi.unstubAllGlobals()
})

/**
 * Builds the form under test.
 *
 * @param resetOnSuccess - Whether a success empties the fields.
 * @param confirm - The question asked before sending; none when omitted.
 * @returns The form block.
 */
const form = (resetOnSuccess = false, confirm?: string): PluginFormBlock => ({
  kind: PluginBlockKind.Form,
  title: 'New site',
  fields: [
    { key: 'name', label: 'Name', type: PluginFieldType.Text, required: true },
    { key: 'pages', label: 'Pages', type: PluginFieldType.Number, placeholder: 'How many' },
    { key: 'notes', label: 'Notes', type: PluginFieldType.Textarea },
    { key: 'token', label: 'Token', type: PluginFieldType.Secret },
    { key: 'public', label: 'Public', type: PluginFieldType.Boolean },
  ],
  submit: { route: { method: 'post', path: '/sites' }, label: 'Create', resetOnSuccess, confirm },
})

describe('PluginFormBlock', () => {
  it('gives every text field a placeholder and hides a secret', async () => {
    const { wrapper } = await mountPluginView([form()])

    expect(wrapper.get('input[data-testid="plugin-form-name"]').attributes('placeholder')).toBe('Name')
    expect(wrapper.get('[data-testid="plugin-form-pages"] input').attributes('placeholder')).toBe('How many')
    expect(wrapper.get('textarea[data-testid="plugin-form-notes"]').attributes('placeholder')).toBe('Notes')
    expect(wrapper.get('input[data-testid="plugin-form-token-input"]').attributes('type')).toBe('password')
  })

  it('draws each field type with its one kit control', async () => {
    const { wrapper } = await mountPluginView([form()])

    expect(wrapper.find('[data-testid="plugin-form-token-input"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="plugin-form-pages"] input').exists()).toBe(true)
    expect(wrapper.find('textarea[data-testid="plugin-form-notes"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="plugin-form-public"]').exists()).toBe(true)
  })

  it('sends the typed body and shows the plugin sentence, then empties the fields', async () => {
    let sent: unknown = null
    const { wrapper } = await mountPluginView([form(true)], {
      routes: {
        [`POST ${ext('sites')}`]: (body) => {
          sent = body
          return json({ message: 'Created.' })
        },
      },
    })

    await wrapper.get('input[data-testid="plugin-form-name"]').setValue('Shop')
    await wrapper.get('[data-testid="plugin-form-pages"] input').setValue('3')
    await wrapper.get('[data-testid="plugin-form-public"]').trigger('click')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(sent).toEqual({ name: 'Shop', pages: 3, notes: '', token: '', public: true })
    expect(wrapper.get('[data-testid="plugin-form-message"]').text()).toBe('Created.')
    expect((wrapper.get('input[data-testid="plugin-form-name"]').element as HTMLInputElement).value).toBe('')
  })

  it('shows the API sentence under the field it names', async () => {
    const { wrapper } = await mountPluginView([form()], {
      routes: { [`POST ${ext('sites')}`]: () => invalid('Check the fields.', { Name: ['Name is taken.'] }) },
    })

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.get('[data-testid="plugin-form-name-error"]').text()).toBe('Name is taken.')
    expect(wrapper.get('[data-testid="plugin-form-message"]').text()).toBe('Check the fields.')
  })

  it('sends at once when the submit has no confirmation', async () => {
    const { wrapper, fetch } = await mountPluginView([form()], {
      routes: { [`POST ${ext('sites')}`]: () => json({}) },
    })

    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(wrapper.find('[data-testid="dialog-confirm"]').exists()).toBe(false)
    expect(requestsOf(fetch)).toEqual([`POST ${ext('sites')}`])
  })

  it('asks first and sends nothing when the reader cancels', async () => {
    const { wrapper, fetch } = await mountPluginView([form(false, 'Create the site?')], {
      routes: { [`POST ${ext('sites')}`]: () => json({}) },
    })

    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(fetch).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Create the site?')

    await wrapper.get('[data-testid="dialog-cancel"]').trigger('click')
    await flushPromises()
    expect(fetch).not.toHaveBeenCalled()
    expect(wrapper.text()).not.toContain('Create the site?')
  })

  it('sends the body as it was at submit time once the reader confirms', async () => {
    let sent: unknown = null
    const { wrapper, fetch } = await mountPluginView([form(false, 'Create the site?')], {
      routes: {
        [`POST ${ext('sites')}`]: (body) => {
          sent = body
          return json({ message: 'Created.' })
        },
      },
    })

    await wrapper.get('input[data-testid="plugin-form-name"]').setValue('Shop')
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    await wrapper.get('input[data-testid="plugin-form-name"]').setValue('Changed')
    expect(fetch).not.toHaveBeenCalled()

    await wrapper.get('[data-testid="dialog-confirm"]').trigger('click')
    await flushPromises()

    expect(sent).toEqual({ name: 'Shop', pages: '', notes: '', token: '', public: false })
    expect(wrapper.get('[data-testid="plugin-form-message"]').text()).toBe('Created.')
  })
})
