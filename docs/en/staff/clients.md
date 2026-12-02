---
title: Clients, users and contacts
description: "Manage Hostpanel client accounts: the client list, adding a client, profile, users and contacts, and suspending, deactivating or closing an account."
keywords: "clients, client accounts, users, contacts, suspend client"
---

# Clients, users and contacts <Label type="admin" />

## The client list

Open **Clients** from the main menu to see every client account.

**Filters:** Client / Company Name, Email Address, Phone Number, Status.

**Columns:** ID, Name, Email, Company, 2FA, Joined, Status. A **User Deleted** badge appears when the underlying user account has been removed.

**Client statuses**

| Status | What it blocks |
|--------|----------------|
| Active | Nothing blocked |
| Inactive | Cannot place new orders or log in |
| Suspended | Cannot place orders, pay online, or make account changes |
| Closed | Account is permanently closed; no actions are allowed |

## Add a client

Go to **Clients → Add New Client**.

<Steps>
<li>

**Account Owner**: choose **Create a new user** to create a brand-new login, or **Associate with an existing user** to link the client record to a user who already has an account.

</li>
<li>

**Profile Details**: first name, last name, company name, phone number.

</li>
<li>

**Address & Billing**: street address, city, state, postcode, country, **Currency** (cannot be changed once the client has been invoiced), **Payment Method**, and **Billing Contact**.

</li>
<li>

**Email Notifications**: choose which system emails this client receives.

</li>
<li>

**Settings**: tick the options that apply:

- **Overdue Notices**: send payment overdue emails
- **Tax Exempt**: no tax rate can be set on their invoices
- **Tax ID**: the client's tax or VAT number, optional text kept on the client record (it is not validated)
- **Tax Exemption Reason**: optional note on why the client is tax exempt
- **Separate Invoices**: one invoice per order line
- **Disable CC Processing**: skip automatic card charges
- **Marketing Emails Opt-in**: include in marketing campaigns
- **Status Update**: notify the client of service status changes
- **Allow Single Sign-On**: allow SSO login for this account

</li>
<li>

**Admin Notes**: private notes visible only to staff.

</li>
<li>

Click **Create Client**.

</li>
</Steps>

<Callout type="warning">
Once a client has been invoiced, their currency cannot be changed (<code>CLIENT_CURRENCY_ALREADY_INVOICED</code>). Choose it carefully when creating the account.
</Callout>

<Callout type="note">
When the operator has set <code>Limits__MaxClients</code> (see <a href="../operators/configuration#instance-limits">Instance limits</a>) and the installation already holds that many clients, creating one more is refused with <code>INSTANCE_CLIENT_LIMIT_REACHED</code> (409). The same limit refuses a new registration and a first order that would create a client. With no limit set, nothing changes.
</Callout>

## The client summary

Open a client and click **Summary**. The page shows:

- **Client Information**: contact and billing details at a glance.
- **Other Information**: account settings and notes.
- **VAT number**: the client's VAT number (Tax ID), the status of its last check (Valid, Not valid or Not checked), the date of that check and the registered name and address the service returned. **Check again** runs the check now. See [VAT numbers and the reverse charge](billing.md#vat-numbers-and-the-reverse-charge).
- **Invoices / Billing**: invoice counters and financial totals: Gross Revenue, Client Expenses, Net Income, Credit Balance.
- **Products / Services**: active and past services.
- **Recent Emails**: last few emails sent to the client.
- **Admin Notes**: staff-only notes.
- **Current Quotes**: open quotes.

Quick links at the top right: **Create Invoice**, **Add Billable Item**, **Create New Quote**, **Open New Ticket**.

## Profile

Click **Profile** to edit the client's contact details, billing address, currency, payment method, and account settings. Click **Save Changes** to apply.

## Services

Go to **Services** to see every client service, or click the **Products / Services** tab of a client to see that client's services. Use the search box to find a service by its domain (the registered domain linked to it counts too), by the name of its product or by its id, and the Filters button to narrow the list by Status (Pending, Active, Suspended, Terminated), by Product and by Billing Cycle. Each applied filter shows as a chip you can remove, and Clear all removes them at once. A typed `%` or `_` is searched as the character itself. The search, the filters and the page stay in the address, so a link or a reload opens the same list.

## Users of a client account

Click the **Users** tab. Each client account has one **Owner** and may have additional **Users**.

- **+ Add User**: choose **Search Existing** to link a user who already has a login, or **Invite by Email** to send an invitation.
- **Transfer Ownership**: pass the Owner role to another user on the account.
- **Remove**: remove a user from the account.

The owner cannot be removed until ownership is transferred to someone else (`CLIENT_OWNER_CANNOT_BE_REMOVED`). You cannot transfer ownership to someone who is already the owner (`CLIENT_TRANSFER_SAME_OWNER`).

## Contacts

Click the **Contacts** tab to manage additional email contacts for this client. Contacts receive copies of emails but cannot log in.

- **Add**: fill in the contact form and save.
- **Edit**: update an existing contact.
- **Delete**: remove the contact permanently.

Two contacts on the same client account cannot share an email address (`CONTACT_EMAIL_IN_USE`).

## All users

Go to **Clients → Manage Users** to see every user across all client accounts. Type a name or an email address in the search box to narrow the list; the search and the page stay in the address, so a link or a reload opens the same list. From this screen you can:

- **Send Password Reset Email**: sends a reset link to the user's email address. <Label type="local" /> Local accounts only; not available for SSO users.
- **Change Password**: set a new password directly. <Label type="local" /> Local accounts only.

## Suspend, deactivate, and close

| Action | Allowed when | Error if not allowed |
|--------|-------------|----------------------|
| Suspend | Active or Inactive | `CLIENT_SUSPEND_NOT_ALLOWED` |
| Deactivate | Any status except Suspended and Closed (no-op on Inactive) | `CLIENT_DEACTIVATE_NOT_ALLOWED` |
| Activate | Inactive or Suspended | `CLIENT_ACTIVATE_NOT_ALLOWED` |
| Close | Active, Inactive, or Suspended | `CLIENT_CLOSE_NOT_ALLOWED` |

A closed account cannot be reopened through the admin panel (`CLIENT_ACTIVATE_NOT_ALLOWED`).

## Plan changes

Open **Clients, Plan Changes** to review the plan change requests of clients. Filter by status, then **Approve** or **Reject** a pending request, with an optional note. Approving applies the new plan (a provisioned service is changed on the hosting panel first); rejecting an upgrade cancels its unpaid invoice, and cancelling the unpaid invoice of an approved upgrade rejects the request. A downgrade waits here only when the setting `billing.plan_change.auto_approve_downgrades` is off, which is the default. The **Plan changes** link on a client's service page shows the history of that service. A downgrade credit appears in the client's credit history as `PlanChangeCredit`.
