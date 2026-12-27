/** An invitation to a client account that nobody has accepted yet, as the API lists it; it carries no token. */
export interface ClientInvitationItem {
  /** Invitation id. */
  id: number
  /** The invited address. */
  email: string
  /** First name of the invitee. */
  firstName: string
  /** Last name of the invitee. */
  lastName: string
  /** Permissions acceptance grants, as bit-flags integer. */
  permissions: number
  /** When the invitation was created. */
  createdAt: string
  /** When the link stops being accepted. */
  expiresAt: string
  /** True when that moment has passed. */
  isExpired: boolean
}
