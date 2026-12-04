/** A plan a service can move to, as `GET /api/portal/client/services/{id}/plan-change-options` returns it. */
import type { ServiceChangeType } from '~/types/servicechangetype'

/** One plan a service can move to, with the prorated amount worked out before the client confirms. */
export interface ServicePlanChangeOption {
  /** The plan's product id. */
  productId: number
  /** The plan's display name. */
  name: string
  /** Whether the move is an upgrade or a downgrade. */
  type: ServiceChangeType
  /** What the service is billed per cycle on the plan: its price plus the carried options. */
  newRecurringAmount: number
  /** The prorated difference for the rest of the cycle, never negative: charged for an upgrade, credited for a downgrade. */
  prorationAmount: number
  /** ISO 4217 code of the client's billing currency. */
  currencyCode: string
  /** The plan's own price per billing cycle, without options. */
  planPrice: number
  /** The service's options the plan offers too, at the plan's prices. */
  carriedOptions: ServicePlanChangeOptionLine[]
  /** The service's options the plan does not offer; they end with the move. */
  droppedOptions: ServicePlanChangeOptionLine[]
}

/** One configurable option a plan change carries over or drops. */
export interface ServicePlanChangeOptionLine {
  /** The option group's question. */
  groupName: string
  /** The option chosen, or null for a quantity or text group that holds none. */
  optionName: string | null
  /** How many units; 1 for every type but a quantity group. */
  quantity: number
  /** The value typed for a text group, or null. */
  textValue: string | null
  /** What the option adds to every renewal: on the new plan when carried, on the current plan when dropped. */
  recurringAmount: number
}
