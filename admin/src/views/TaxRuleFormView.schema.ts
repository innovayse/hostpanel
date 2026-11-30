/**
 * Skeleton schema of the tax rule form: one single column card under the page title.
 *
 * The card holds the rule's name, the country (or the default rule), the optional region, the tax type, who the rule applies to,
 * the rate and the enabled switch. The keys are the
 * wire names of the payload, so a field the API refused shows its sentence without a mapping.
 */
import { SkeletonFieldKind, SkeletonKind } from '@/utils/ui/skeletonSchema'
import type { FormSkeletonSchema } from '@/utils/ui/skeletonSchema'

/** What the tax rule form is made of. */
const schema: FormSkeletonSchema = {
  kind: SkeletonKind.Form,
  header: {},
  columns: [
    [
      {
        key: 'rule',
        columns: 1,
        fields: [
          { key: 'name', label: 'taxRules.form.name.label', required: true },
          { key: 'country', label: 'taxRules.form.country.label', required: true },
          { key: 'region', label: 'taxRules.form.region.label' },
          { key: 'type', label: 'taxRules.form.type.label', required: true },
          { key: 'appliesTo', label: 'taxRules.form.appliesTo.label', required: true },
          { key: 'ratePercent', label: 'taxRules.form.rate.label', required: true },
          { key: 'isEnabled', label: 'taxRules.form.enabled.label', kind: SkeletonFieldKind.Toggle },
        ],
      },
    ],
  ],
}

export default schema
