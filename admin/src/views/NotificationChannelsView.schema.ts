/**
 * Skeleton schema of the notification channels screen: a header over one card per channel, each with its language and
 * the events it receives.
 */
import { navTitleKey } from '@/lib/navigation'
import { AppRoute } from '@/lib/routes'
import { SkeletonKind } from '@/utils/ui/skeletonSchema'
import type { DetailSkeletonSchema } from '@/utils/ui/skeletonSchema'

/** What the notification channels screen is made of. */
const schema: DetailSkeletonSchema = {
  kind: SkeletonKind.Detail,
  header: {
    title: navTitleKey(AppRoute.SettingsNotificationChannels),
    subtitle: 'notificationChannels.subtitle',
  },
  columns: [
    [
      {
        key: 'channel',
        title: 'notificationChannels.language',
        rows: ['notificationChannels.events'],
      },
    ],
  ],
}

export default schema
