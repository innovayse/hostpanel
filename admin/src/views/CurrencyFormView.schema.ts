/**
 * Skeleton schema of the currency form: one column of two cards under the page title.
 *
 * The display card holds the codes, the prefix and suffix side by side, the live format sample and the decimals; the rate
 * card holds the rate to the base and the enabled switch.
 */
import { SkeletonFieldKind, SkeletonKind, SkeletonSpan } from '@/utils/ui/skeletonSchema'
import type { FormSkeletonSchema } from '@/utils/ui/skeletonSchema'

/** What the currency form is made of. */
const schema: FormSkeletonSchema = {
  kind: SkeletonKind.Form,
  header: {},
  columns: [
    [
      {
        key: 'display',
        title: 'currencies.form.display',
        columns: 2,
        fields: [
          { key: 'code', label: 'currencies.form.code.label' },
          { key: 'numeric', label: 'currencies.form.numeric.label' },
          { key: 'prefix', label: 'currencies.form.prefix.label' },
          { key: 'suffix', label: 'currencies.form.suffix.label' },
          { key: 'sample', span: SkeletonSpan.Full },
          { key: 'decimals', label: 'currencies.form.decimals' },
        ],
      },
      {
        key: 'rate',
        title: 'currencies.form.rate',
        columns: 1,
        fields: [
          { key: 'rateToBase', label: 'currencies.form.rateToBase' },
          { key: 'isEnabled', label: 'currencies.form.enabled.label', kind: SkeletonFieldKind.Toggle },
        ],
      },
    ],
  ],
}

export default schema
