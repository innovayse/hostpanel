/**
 * Tests for TrialReminderDays: the chips, adding and removing a reminder, the refused values, the limit and the line
 * saying when the emails go out.
 */
import { describe, expect, it } from 'vitest'
import TrialReminderDays from '@/components/settings/TrialReminderDays.vue'
import { mountScreen } from '../../helpers/mount'

/**
 * Mounts the field.
 *
 * @param props - What differs from two reminders on a 14-day trial.
 * @returns The mounted field.
 */
const mountField = async (props: Record<string, unknown> = {}) =>
  (await mountScreen(TrialReminderDays, { modelValue: [3, 1], trialDays: 14, max: 5, ...props })).wrapper

/**
 * Types a number and presses Add.
 *
 * @param wrapper - The mounted field.
 * @param value - The text typed.
 * @returns A promise that settles once the click is handled.
 */
const add = async (wrapper: Awaited<ReturnType<typeof mountField>>, value: string): Promise<void> => {
  await wrapper.get('[data-testid="trial-reminder-input"] input').setValue(value)
  await wrapper.get('[data-testid="trial-reminder-add"]').trigger('click')
}

describe('TrialReminderDays', () => {
  it('shows a chip for each reminder and the days of the trial the emails go out on', async () => {
    const wrapper = await mountField()

    expect(wrapper.get('[data-testid="trial-reminder-3"]').text()).toBe('3 days before')
    expect(wrapper.get('[data-testid="trial-reminder-1"]').text()).toBe('1 day before')
    expect(wrapper.get('[data-testid="trial-reminder-summary"]').text()).toContain('11 and 13')
  })

  it('adds a reminder in its place', async () => {
    const wrapper = await mountField()

    await add(wrapper, '7')

    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([[7, 3, 1]])
  })

  it('adds the number left in the field when the field is left', async () => {
    const wrapper = await mountField()

    await wrapper.get('[data-testid="trial-reminder-input"] input').setValue('5')
    await wrapper.get('[data-testid="trial-reminder-input"]').trigger('focusout')

    expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual([[5, 3, 1]])
  })

  it('tells the form while a number is typed that is not yet a reminder', async () => {
    const wrapper = await mountField()

    await add(wrapper, '30')

    expect(wrapper.emitted('update:pending')?.at(-1)).toEqual([true])
  })

  it('removes a reminder', async () => {
    const wrapper = await mountField()

    await wrapper.get('[data-testid="trial-reminder-remove-3"]').trigger('click')

    expect(wrapper.emitted('update:modelValue')).toEqual([[[1]]])
  })

  it.each([
    ['not before the end of the trial', '14', 'fewer days'],
    ['repeated', '3', 'already added'],
    ['a fraction', '2.5', 'whole number']
  ])('does not add a reminder that is %s and says why', async (_label, value, reason) => {
    const wrapper = await mountField()

    await add(wrapper, value)

    expect(wrapper.emitted('update:modelValue')).toBeUndefined()
    expect(wrapper.get('[data-testid="trial-reminder-refusal"]').text()).toContain(reason)
  })

  it('takes no further reminder at the limit', async () => {
    const wrapper = await mountField({ max: 2 })

    expect(wrapper.get('[data-testid="trial-reminder-input"] input').attributes('disabled')).toBeDefined()
    expect(wrapper.get('[data-testid="trial-reminder-add"]').attributes('disabled')).toBeDefined()
  })

  it('says that nothing is sent without a reminder', async () => {
    const wrapper = await mountField({ modelValue: [] })

    expect(wrapper.get('[data-testid="trial-reminder-summary"]').text()).toBe('No reminders will be sent.')
  })

  it('marks a reminder the shortened trial no longer holds', async () => {
    const wrapper = await mountField({ trialDays: 2 })

    expect(wrapper.find('[data-testid="trial-reminder-outside"]').exists()).toBe(true)
  })
})
