/**
 * One invitation nobody has accepted yet, as `GET /api/portal/client/users/invitations` lists it.
 * Mirrors the backend `PendingInvitationDto` one to one (the BFF forwards it unmapped); it carries no token.
 *
 * @module types/pendinginvitation
 */

/** An unaccepted invitation to the client account. */
export interface PendingInvitation {
  /** Invitation id. */
  id: number
  /** The invited address. */
  email: string
  /** Given name of the invitee. */
  firstName: string
  /** Family name of the invitee. */
  lastName: string
  /** Permissions acceptance grants, as a bit-flags integer. */
  permissions: number
  /** ISO 8601 time the invitation was created. */
  createdAt: string
  /** ISO 8601 time the link stops being accepted. */
  expiresAt: string
  /** Whether that time has passed. */
  isExpired: boolean
}
