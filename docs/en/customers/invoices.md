---
title: Invoices and paying
description: "View and pay Hostpanel invoices, read invoice statuses, download a PDF and find out why a service was suspended."
keywords: "client invoices, pay invoice, invoice pdf, service suspended"
---

# Invoices and paying

## Your invoices

<DemoLink clientPath="/invoices" />

Go to **Invoices**. The page has three tabs: **All**, **Unpaid** and **Paid**. Click an invoice to open it.

An invoice page shows: **Issued**, **Due Date**, **Date Paid**, **Subtotal**, **Tax**, **Credit Applied** and **Total**.

### Invoice statuses

| Status | What it means |
|--------|--------------|
| Unpaid | Payment is due |
| Overdue | The due date has passed and the invoice is not paid |
| Payment Pending | A payment was started and has not arrived yet, for example a bank transfer you still have to make. It counts among your unpaid invoices until the payment is confirmed |
| Paid | Paid in full |
| Cancelled | The invoice was cancelled and no payment is needed |
| Refunded | A refund was issued |
| Partially Refunded | Part of the payment has been refunded |
| Collections | The invoice has been sent to collections |

Draft invoices are not shown to customers.

## Payer {#payer}

The invoice of an order has a **Payer** card with the [payer](./ordering#payer) of that order. If you have the permission to place orders, you can correct it with **Edit payer** and **Save**. If the card says **No payer is recorded.**, you can add one there. An invoice that no order was placed for, such as an automatic renewal, has no payer. The payer does not change who the invoice is addressed to.

## Pay an invoice

<DemoLink clientPath="/invoices" />

<Steps>
<li>

Open the invoice and click **Pay Now**.

</li>
<li>

The **Make Payment** page opens. Choose a **Payment Method**.

</li>
<li>

Click **Submit Payment**. For card payments you are taken to your provider's secure payment page.

</li>
</Steps>

If the invoice is only partly paid, the page shows **Balance Due** (amount still owed) and **Payments to Date** (amount already paid).

## After paying

The payment result page shows one of the following:

| Result | What it means |
|--------|--------------|
| **Payment successful** | Payment confirmed. |
| **Payment is being confirmed** | The gateway has not responded yet. Click **Check again** to refresh. |
| **Payment was not completed** | No money was taken. Click **Try paying again**. |
| **We couldn't confirm your payment** | Do not pay again yet. Contact support to check what happened. |
| **No payment to check** | Nothing to show: you may have arrived here by mistake. |

## Your credit

Go to **Credit** to see your balance and every movement of it: when it moved, why, which invoice it concerned, how much it changed and what the balance was afterwards. Movements from before the history was kept are not listed; your balance is right regardless.

### Add funds

Click **Add funds**, enter an amount between the two limits shown and continue to payment. Adding funds creates an invoice for that amount, which you pay like any other invoice (by card through an enabled gateway, or by bank transfer). The funds are added to your balance when the payment is confirmed, not before, and you are emailed your new balance. A top-up invoice takes no credit, and it can be refunded by the hosting provider only by hand.

### Pay an invoice with credit

On an unpaid invoice, **Pay with credit** lets you apply part or all of your balance to it. Credit that covers everything the invoice owes pays it. Credit is applied automatically to renewal invoices when the provider has switched that on.

## Your credit notes

Go to **Credit notes** to see the credit notes your hosting provider has issued to you. A credit note is a numbered document that reverses part or all of an invoice you already paid. It is **not the same as your credit balance**, which you spend on invoices.

Each line shows its number, the date, the invoice it concerns, where the value went (to your credit balance, or back to your payment method), the total and whether it stands or was voided. A voided note keeps its number and stays in the list. Click **Download PDF** to save the note in your language. You see only your own notes, and you are emailed each one when it is issued.

## Download a PDF

Open an invoice and click **Download PDF** to save a copy.

## Why was my service suspended?

An unpaid renewal invoice can suspend your service after a few days. Paying it brings the service back.

The service page shows the reason for suspension:

- "Suspended by our staff."
- "Suspended because an invoice is overdue."
- "Suspended because the domain has expired."

<Callout type="tip">
Paying the overdue invoice brings a suspended service back automatically.
</Callout>

