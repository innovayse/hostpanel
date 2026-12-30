using Innovayse.Hostpanel.Shared.Constants;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Shared.Controllers;

/// <summary>
/// The one place an error code becomes an HTTP status and a title. Exact codes first, then
/// tokens, first match wins, in that order.
/// </summary>
/// <remarks>
/// The generic arms (<c>RATE_LIMIT</c>, <c>_LOCKED</c>, <c>_UPSTREAM_FAILED</c>, hostpanel's
/// <c>_SEND_FAILED</c>/<c>_TOO_LARGE</c>/<c>_TOKEN_INVALID</c>, <c>_NOT_CONFIGURED</c>)
/// sit after every specific row, so <c>SHARE_NOT_FOUND_UPSTREAM_FAILED</c> is still 404 and
/// <c>VALIDATION_NOT_CONFIGURED</c> still 422. A code that merely contains <c>RATE_LIMIT</c> answers
/// 429: name new codes so they do not contain that token unless that status is meant.
/// </remarks>
public static class StatusMapping
{
    /// <summary>Maps an error code to the status and title the response carries.</summary>
    /// <param name="errorCode">The handler's code, SCREAMING_SNAKE.</param>
    /// <returns>The status and the title; 400 "Bad Request" for a code no row names.</returns>
    public static ErrorStatus For(string errorCode)
    {
        return errorCode switch
        {
            SharedErrorCodes.InvalidRequest => new(400, "Bad Request"),
            // Reserved for ExceptionHandlingMiddleware (FluentValidation → 400). Exact row above the
            // VALIDATION token so a stray handler use still answers 400; handler codes use
            // *_VALIDATION_FAILED → 422.
            SharedErrorCodes.ValidationError => new(400, "Validation Failed"),
            "QUOTA_EXCEEDED" or "LIMIT_EXCEEDED" => new(402, "Payment Required"),
            // Exact row: the first invoice must be paid before the client may set the service up.
            "SERVICE_FIRST_INVOICE_UNPAID" => new(402, "Payment Required"),
            // Exact row: the proration invoice of an upgrade must be paid before the plan changes.
            "SERVICE_CHANGE_INVOICE_UNPAID" => new(402, "Payment Required"),
            "PAYLOAD_TOO_LARGE" => new(413, "Content Too Large"),
            "CONTENT_REJECTED" => new(422, "Unprocessable Content"),
            "CONFIRMATION_REQUIRED" => new(409, "Conflict"),
            // Exact row: the plugin answered with a gateway order that already stands for another charge.
            "GATEWAY_ORDER_ID_REUSED" => new(409, "Conflict"),
            "CONCURRENCY_LIMITED" => new(429, "Too Many Requests"),
            "UPLOAD_FAILED" => new(502, "Bad Gateway"),
            // Exact row: the upload folder refuses the write, a fault of the deployment's volume ownership and not of the
            // request or the caller's credentials; the name carries no token for a generic arm.
            "STORAGE_NOT_WRITABLE" => new(503, "Service Unavailable"),
            // Exact row: the code names a policy, not a missing grant, so no FORBIDDEN token is in it.
            SharedErrorCodes.DemoActionDisabled => new(403, "Forbidden"),
            // Capacity, not configuration: naming it *_NOT_CONFIGURED would answer correctly by
            // accident and mislabel a full fleet as an unfinished deployment.
            "NO_ELIGIBLE_SERVER" => new(503, "Service Unavailable"),
            // Exact row: the server a service is pinned to is gone, a state conflict only staff can cure (not capacity); the name
            // carries no token for a generic arm.
            "PROVISIONING_PINNED_SERVER_MISSING" => new(409, "Conflict"),
            // Exact row: the wanted username is in use on the server, a conflict another username solves; the name carries no
            // token for a generic arm.
            "PROVISIONING_USERNAME_TAKEN" => new(409, "Conflict"),
            // Exact row: the panel could not be asked or its answer was lost, so the outcome is unknown and a retry
            // settles it; the name carries no token for a generic arm.
            "PROVISIONING_OUTCOME_UNKNOWN" => new(503, "Service Unavailable"),
            // Exact row: the panel accepted the account and is still creating it, a retry signal like the unknown outcome above;
            // the name carries no token for a generic arm.
            "PROVISIONING_PENDING" => new(503, "Service Unavailable"),
            // Exact row: the plugin that serves the server's panel is switched off, unconfigured or broken, a dependency that
            // cannot answer now (503 with Retry-After), and the name carries no token for a generic arm.
            "PANEL_PLUGIN_UNAVAILABLE" => new(503, "Service Unavailable"),
            // Exact rows: the panel refused the action because of the service's own state or data (a conflict), and
            // PANEL_ACCOUNT_NOT_FOUND must not answer 404, which would read as a missing route; the names carry no CONFLICT /
            // ALREADY token and one carries NOT_FOUND.
            "PANEL_OPERATION_NOT_SUPPORTED" or "PANEL_ACCOUNT_NOT_FOUND" or "PANEL_PACKAGE_UNKNOWN" or "PANEL_USERNAME_INVALID"
                or "PANEL_DOMAIN_INVALID" or "PANEL_PASSWORD_REJECTED" or "PANEL_IMAGE_UNKNOWN" or "PANEL_LIMIT_REACHED"
                or "PANEL_CSR_INVALID" or "PANEL_DCV_METHOD_NOT_ALLOWED" or "PANEL_PRODUCT_UNKNOWN" or "PANEL_VALIDATION_FAILED"
                or "PANEL_NOT_ISSUED_YET" or "PANEL_ADDRESS_INVALID" or "PANEL_ADDRESS_TAKEN" => new(409, "Conflict"),
            // Exact rows: the panel refused the host's own credentials or the request outright, an upstream failure (502); the
            // access denied code must not answer 403, which would read as the caller lacking a permission.
            "PANEL_ACCESS_DENIED" or "PANEL_REFUSED" => new(502, "Bad Gateway"),
            // Exact row: the SKU of a plugin's offer is fixed, a state conflict whose name carries no CONFLICT / ALREADY token.
            "PRODUCT_SKU_OWNED_BY_PLUGIN" => new(409, "Conflict"),
            "PRODUCT_OFFER_UNAVAILABLE" or "PRODUCT_OFFER_REMOVED" or "PRODUCT_ONE_TIME_CHECKOUT_ONLY" or "CREDIT_NOTE_OFFER_REFUND_ONLY" or "REFUND_ABOVE_PLUGIN_LIMIT" => new(409, "Conflict"),
            // Exact row: the order number sequence outgrew the configured number length, a state of
            // the deployment rather than of the request, and the name carries no token for it.
            "ORDER_NUMBER_RANGE_EXHAUSTED" => new(503, "Service Unavailable"),
            // Exact rows: the account a service is added for is not on the server, or the panel cannot say, so the admin has to
            // confirm it: a state conflict, and neither name carries a CONFLICT / ALREADY token.
            "SERVICE_HOSTING_ACCOUNT_NOT_ON_SERVER" or "SERVICE_HOSTING_ACCOUNT_UNVERIFIED" => new(409, "Conflict"),
            // Exact rows: the service or the server is not on a virtual server platform, so a virtual server action or read does not
            // apply to it, a state conflict, and the names carry no CONFLICT token.
            "SERVICE_NOT_VIRTUAL_SERVER" or "SERVER_NOT_VIRTUAL_SERVER" or "SERVICE_SSH_KEY_ONLY" => new(409, "Conflict"),
            // Exact rows: the service or the server is not a licence one, or its product names no vendor product: a state conflict like the
            // virtual server rows above; the names carry no CONFLICT token.
            "SERVICE_NOT_LICENCE" or "SERVER_NOT_LICENCE" or "LICENCE_PRODUCT_MISSING" or "SERVICE_LICENCE_NO_SETUP" => new(409, "Conflict"),
            // Exact rows: the service or the server is not a certificate one,
            "SERVICE_NOT_CERTIFICATE" or "SERVER_NOT_CERTIFICATE" => new(409, "Conflict"),
            // Exact rows: the certificate request the client sent is refused by the host's own checks, before anything is
            // ordered: the client fixes the CSR or the form (422). The names carry no VALIDATION token.
            "CERTIFICATE_CSR_INVALID" or "CERTIFICATE_CSR_KEY_WEAK" or "CERTIFICATE_CSR_SIGNATURE_WEAK"
                or "CERTIFICATE_PRIVATE_KEY_REFUSED" or "CERTIFICATE_CSR_SANS_MISMATCH"
                or "CERTIFICATE_NAME_INVALID" or "CERTIFICATE_TOO_MANY_NAMES" or "CERTIFICATE_DCV_METHOD_NOT_ALLOWED"
                or "CERTIFICATE_DCV_APPROVER_INVALID" or "CERTIFICATE_ORGANIZATION_REQUIRED" or "CERTIFICATE_REQUEST_INVALID"
                => new(422, "Unprocessable Content"),
            // Exact rows: the certificate's state or its product's setup stands in the way of the action, a state conflict.
            "CERTIFICATE_ORDER_STATE_INVALID" or "CERTIFICATE_ORDER_INVALID" or "CERTIFICATE_NOT_ISSUED" or "CERTIFICATE_PRODUCT_UNKNOWN"
                => new(409, "Conflict"),
            // Exact row: the plugin answered a certificate the host cannot store, an upstream fault.
            "CERTIFICATE_ISSUED_INVALID" => new(502, "Bad Gateway"),
            // Exact rows: the stored service or product is not ready to provision, a state conflict
            // rather than a malformed request, and neither name carries a CONFLICT token.
            "SERVICE_HOSTING_DETAILS_MISSING" or "PRODUCT_PACKAGE_MISSING" or "PRODUCT_SERVER_GROUP_REQUIRED" => new(409, "Conflict"),
            // Exact rows: the campaign's or the recipient's state stands in the way of the action, a state conflict (409),
            // and none of the names carries a CONFLICT / ALREADY token for the generic arms.
            "CAMPAIGN_NOT_DRAFT" or "CAMPAIGN_NOT_SCHEDULED" or "CAMPAIGN_NOT_SENDING" or "CAMPAIGN_RECIPIENT_NOT_PENDING" or "CAMPAIGN_SIGN_IN_UNAVAILABLE"
                => new(409, "Conflict"),
            // Exact row: only a terminated service has a termination date to correct, so the stored
            // status stands in the way (a state conflict), and the name carries no CONFLICT token.
            "SERVICE_NOT_TERMINATED" => new(409, "Conflict"),
            // Exact row: the order is not in the review state the action needs, a state conflict whose name carries no CONFLICT token.
            "ORDER_NOT_UNDER_REVIEW" => new(409, "Conflict"),
            // Exact rows: the product's live-service cap or its one-per-client rule refuses the order, a state conflict
            // whose names carry no CONFLICT / ALREADY token.
            "ORDER_PRODUCT_SOLD_OUT" or "ORDER_PRODUCT_ONE_PER_CLIENT" => new(409, "Conflict"),
            // Exact row: the product has no free trial to order, a state conflict whose name carries no CONFLICT / ALREADY token.
            // (ORDER_TRIAL_ALREADY_USED reaches 409 through the ALREADY token arm.)
            "PRODUCT_TRIAL_NOT_AVAILABLE" => new(409, "Conflict"),
            // Exact rows: the service's trial is not running (convert or terminate it), or is running (its due date is then
            // fixed), a state conflict whose names carry no CONFLICT / ALREADY token.
            "SERVICE_NOT_IN_TRIAL" or "SERVICE_TRIAL_DUE_DATE_FIXED" or "SERVICE_ONE_TIME_NEVER_RENEWS" or "SERVICE_ONE_TIME_NOTHING_TO_MANAGE" => new(409, "Conflict"),
            // Exact rows: fraud detection refused the request, or the free trial needs a verified email: a policy refusal and not a malformed request.
            "ORDER_FRAUD_REJECTED" or "REGISTRATION_FRAUD_REJECTED" or "TRIAL_EMAIL_NOT_VERIFIED" => new(403, "Forbidden"),
            // Exact row: the plan change request is in a status that refuses the move, or the service left its plan since it was
            // made, a state conflict whose name carries no CONFLICT / ALREADY token for the generic arms.
            "SERVICE_CHANGE_INVALID_STATE" => new(409, "Conflict"),
            // A plugin shipped with the build: the request is well-formed, the target's state refuses it.
            "PLUGIN_BUILT_IN" => new(409, "Conflict"),
            "PLUGIN_APPLY_FAILED" => new(409, "Conflict"),
            "HOST_DRAINING" => new(503, "Service Unavailable"),
            // Exact row: a package whose assembly file name another plugin ships is a bad upload, a 400 like the host
            // assembly refusal; the CONFLICT in the name must not reach the generic arm below that answers 409.
            "PLUGIN_ASSEMBLY_CONFLICT" => new(400, "Bad Request"),
            // Exact row: a terminated service cannot change status, a refusal of the request itself (400) like the other
            // two status reasons; the _LOCKED ending must not reach the generic arm below that answers 423.
            "SERVICE_TERMINATED_STATUS_LOCKED" => new(400, "Bad Request"),
            // An upload older than the installed version, and a purge of data whose plugin is still installed: the target's state refuses it.
            "PLUGIN_DOWNGRADE_REFUSED" or "PLUGIN_STILL_INSTALLED" => new(409, "Conflict"),
            // Exact row: the package is well formed, but the running host version is outside the range it declares.
            "PLUGIN_HOST_VERSION_OUT_OF_RANGE" => new(409, "Conflict"),
            // Exact row: the package is well formed, but it was built against a newer SDK than this host ships.
            "PLUGIN_SDK_NEWER_THAN_HOST" => new(409, "Conflict"),
            // Exact rows: the plugin registry is a dependency of the install, not part of the caller's request. Off in this
            // deployment is a state conflict (409); unreachable, a bad reply, a refused or altered package are a gateway
            // failing (502); no answer in time is a gateway timeout (504); the operator's trust policy declining a
            // package is a refusal (403). None of the names carries a token for the generic arms.
            "PLUGIN_REGISTRY_DISABLED" => new(409, "Conflict"),
            "PLUGIN_REGISTRY_UNAVAILABLE" or "PLUGIN_REGISTRY_RESPONSE_INVALID" or "PLUGIN_REGISTRY_PACKAGE_REFUSED"
                or "PLUGIN_REGISTRY_CHECKSUM_MISMATCH" => new(502, "Bad Gateway"),
            "PLUGIN_REGISTRY_TIMED_OUT" => new(504, "Gateway Timeout"),
            "PLUGIN_REGISTRY_NOT_TRUSTED" => new(403, "Forbidden"),
            // Exact rows: the registry wants a licence key, or refused the one sent. The caller can fix it by entering a
            // key, so 422; never 401 or 403, which the admin panel reads as its own sign-in or permission failing.
            "PLUGIN_REGISTRY_LICENCE_REQUIRED" or "PLUGIN_REGISTRY_LICENCE_INVALID" => new(422, "Unprocessable Content"),
            // Exact rows: the version asked for does not run on this host, or the registry withdrew or flagged it. The request
            // is well formed and the version's state refuses it, a conflict (409); none of the names carries a CONFLICT token.
            "PLUGIN_REGISTRY_HOST_INCOMPATIBLE" or "PLUGIN_REGISTRY_VERSION_YANKED" or "PLUGIN_REGISTRY_VERSION_COMPROMISED"
                => new(409, "Conflict"),
            // Exact rows: this installation's identity towards the registry. The address and the registration state are
            // things the operator fixes (422, 409); a refusal of a signed call is the registry declining us (502); the
            // registry's own limit is a 429. None of the names carries a token for the generic arms.
            "PLUGIN_REGISTRY_INSTANCE_ADDRESS_INVALID" => new(422, "Unprocessable Content"),
            "PLUGIN_REGISTRY_INSTANCE_NOT_VERIFIED" or "PLUGIN_REGISTRY_INSTANCE_REVOKED" or "PLUGIN_REGISTRY_INSTANCE_RESTART_NEEDED"
                => new(409, "Conflict"),
            "PLUGIN_REGISTRY_INSTANCE_SIGNATURE_REJECTED" or "PLUGIN_REGISTRY_INSTANCE_CLOCK_SKEW" or "PLUGIN_REGISTRY_INSTANCE_REPLAY_REJECTED"
                or "PLUGIN_REGISTRY_DOWNLOAD_TICKET_REFUSED" or "PLUGIN_REGISTRY_INSTANCE_CHALLENGE_UNREACHABLE" => new(502, "Bad Gateway"),
            "PLUGIN_REGISTRY_INSTANCE_LIMIT_REACHED" => new(429, "Too Many Requests"),
            // Exact row: a plugin's own code failed the call (a gateway between us and code we do not own, 502); the name
            // carries no token.
            "PLUGIN_FAILED" => new(502, "Bad Gateway"),
            // Exact row: a plugin did not answer within the call time limit (a gateway that timed out, 504); the name carries no token.
            "PLUGIN_TIMEOUT" => new(504, "Gateway Timeout"),
            // Exact row: a plugin's store for this account is full. A quota refusal answers 402 like QUOTA_EXCEEDED
            // (controllers.md), and the code needs its own row because that one matches only the exact code.
            "PLUGIN_STORE_QUOTA_EXCEEDED" => new(402, "Payment Required"),
            // Exact row: the user is not on the caller's account, which reads as absent (404), not as a
            // malformed request; the name carries no NOT_FOUND token for the generic arm to catch.
            "CLIENT_USER_NOT_LINKED" => new(404, "Not Found"),
            // Exact row: the name says "permission", not one of the FORBIDDEN / ACCESS_DENIED tokens the
            // generic arms below catch, and a missing grant is a refusal (403), never a malformed request.
            "CLIENT_PERMISSION_DENIED" => new(403, "Forbidden"),
            // Exact row: a suspended or closed account is refused ordering and online payment. The
            // caller is known and the request well-formed; the account's status forbids it, so 403,
            // and neither name carries a FORBIDDEN token for the generic arm.
            "CLIENT_SUSPENDED" or "CLIENT_CLOSED" or "CLIENT_CARD_PAYMENT_DISABLED" or "CLIENT_SSO_DISABLED" => new(403, "Forbidden"),
            // Exact rows: a contact email that another contact already holds, an owner who cannot be
            // removed, and a closed account whose people and contacts are frozen are state conflicts
            // (409), and none of the names carries a CONFLICT / ALREADY token for the generic arms.
            "CONTACT_EMAIL_IN_USE" or "CLIENT_OWNER_CANNOT_BE_REMOVED" or "CLIENT_RECORD_CLOSED"
                => new(409, "Conflict"),
            // Exact row: an unpaid invoice stands in the way, a state conflict, and the name carries no
            // CONFLICT / ALREADY token for the generic arms to catch.
            "RENEWAL_INVOICE_OPEN" or "CLIENT_TAX_EXEMPT" or "CLIENT_REVERSE_CHARGE_APPLIES" or "CLIENT_CURRENCY_LOCKED_BY_CREDIT" or "CREDIT_TOP_UP_TOO_MANY_OPEN"
                => new(409, "Conflict"),
            // Exact row: the gateway module is off, missing or has no stored credential capability, a state of the
            // deployment rather than a malformed request, and the name carries no CONFLICT / ALREADY token.
            "STORED_CREDENTIALS_NOT_SUPPORTED" => new(409, "Conflict"),
            // Exact row: a stored card charge of the invoice has not finished, a state conflict for cancelling or
            // paying by hand, and the name carries no CONFLICT / ALREADY token.
            "INVOICE_STORED_CHARGE_UNRESOLVED" => new(409, "Conflict"),
            // Exact row: a stored charge of the invoice is held for an operator, the same state conflict.
            "INVOICE_STORED_CHARGE_HELD" => new(409, "Conflict"),
            // Exact rows: no bank transfer waits on the invoice (the second of two confirms lands here), and the admin has bank
            // transfer switched off; both are a state the request cannot change, a conflict, and neither name carries a
            // CONFLICT / ALREADY token for the generic arms.
            "INVOICE_BANK_TRANSFER_NOT_PENDING" or "BANK_TRANSFER_NOT_AVAILABLE" => new(409, "Conflict"),
            // Exact row: the hosted gateway refused or failed the refund, an upstream refusal
            // rather than a malformed request, and neither name carries the _UPSTREAM_FAILED suffix.
            "GATEWAY_REFUND_REFUSED" or "REFUND_ADVICE_UNAVAILABLE" => new(502, "Bad Gateway"),
            // Exact row: a fulfilment plugin's decision stands in the way of the refund, a state
            // conflict, and the name carries no CONFLICT / ALREADY token for the generic arms.
            "REFUND_BLOCKED_BY_PLUGIN" or "GATEWAY_REFUND_CONVERSION_AMBIGUOUS" => new(409, "Conflict"),
            // Exact rows: the registrar's own state stands in the way (no such operation there, the
            // domain not active yet, no privacy subscription), and none of the names carries a
            // CONFLICT / ALREADY token for the generic arms. An import the registrar's list gives no expiry for is the
            // same kind of state: the registrar does not say what the import needs.
            "REGISTRAR_OPERATION_UNSUPPORTED" or "REGISTRAR_DOMAIN_NOT_ACTIVE" or "REGISTRAR_WHOIS_PRIVACY_UNAVAILABLE"
                or "DOMAIN_IMPORT_EXPIRY_UNKNOWN" => new(409, "Conflict"),
            // Exact rows: the name is not free to buy (a state conflict, and the name carries no
            // CONFLICT / ALREADY token); the operator's registrar balance is short, which is the
            // deployment's state rather than the caller's (503).
            "REGISTRAR_DOMAIN_UNAVAILABLE" => new(409, "Conflict"),
            "REGISTRAR_INSUFFICIENT_FUNDS" => new(503, "Service Unavailable"),
            // Exact rows: the registrar's refusal of what the plugin was asked, each a state or a
            // meaning the registrar rejects rather than a malformed request (409 and 422), and the
            // operator's own credentials the registrar turned down (503, as an empty balance is).
            "REGISTRAR_TLD_NOT_SUPPORTED" or "REGISTRAR_TRANSFER_NOT_ALLOWED" => new(409, "Conflict"),
            "REGISTRAR_EPP_CODE_INVALID" or "REGISTRAR_NAMESERVER_INVALID" or "REGISTRAR_DNS_RECORD_INVALID"
                => new(422, "Unprocessable Content"),
            "REGISTRAR_ACCESS_DENIED" => new(503, "Service Unavailable"),
            // Exact rows: the body parsed but a value the registry asks for is missing, unknown or refused by the registrar
            // plugin's own rules, a meaning that is wrong rather than a malformed request.
            "DOMAIN_FIELD_REQUIRED" or "DOMAIN_FIELD_INVALID" or "DOMAIN_FIELD_UNKNOWN" => new(422, "Unprocessable Content"),
            // Exact row: the body parsed but moves no money, a meaning that is wrong rather than a
            // malformed request.
            "TRANSACTION_AMOUNT_REQUIRED" => new(422, "Unprocessable Content"),
            // Exact row: an entry of the credit history stands in the way of the edit or delete, a state conflict, and the
            // name carries a LOCKED suffix that the generic arm below would answer 423 for.
            "TRANSACTION_CREDIT_LOCKED" => new(409, "Conflict"),
            // Exact rows: the credit note is in a state that refuses the action, a conflict with what is stored and not a malformed
            // request; neither name carries a CONFLICT token.
            "CREDIT_NOTE_INVALID_STATE" or "CREDIT_NOTE_NOT_ISSUED" or "CREDIT_NOTE_REFUND_REFERENCE_REQUIRED" or "CREDIT_NOTE_DRAFT_NOT_VOIDABLE"
                or "INVOICE_CREDIT_NOTED_EXCEEDED" or "CREDIT_NOTE_REFUND_NOT_VOIDABLE" => new(409, "Conflict"),

            // Exact rows: the operator capped how many clients or products this installation holds (Limits section) and the cap is
            // full, a state of the installation and not of the request; the names carry no token for a generic arm.
            "INSTANCE_CLIENT_LIMIT_REACHED" or "INSTANCE_PRODUCT_LIMIT_REACHED" => new(409, "Conflict"),

            // SSH key management: the service is the caller's, but its state or the key's binding
            // does not allow the change, or the hosting server did not confirm it.
            "SSH_KEY_LIMIT_REACHED" or "SSH_KEY_STALE" or "SSH_ACCESS_UNAVAILABLE"
                or "SSH_AGENT_NOT_VERIFIED" or "SSH_AGENT_ENDPOINT_IN_USE" => new(409, "Conflict"),
            "SSH_SERVER_UNAVAILABLE" or "SSH_HOST_KEY_UNREADABLE" or "SSH_AGENT_HOST_UNREACHABLE"
                or "SSH_AGENT_PORT_REFUSED" or "SSH_AGENT_CONNECTION_CLOSED" => new(503, "Service Unavailable"),
            // Exact rows: a server, a server group or an administrator account is still needed by
            // other records or by the installation itself, a state conflict whose names carry no
            // CONFLICT / ALREADY token for the generic arms.
            "SERVER_IN_USE" or "SERVER_GROUP_IN_USE" or "USER_CANNOT_DELETE_SELF" or "USER_LAST_ADMIN"
                => new(409, "Conflict"),
            // Exact rows: a category or client group that still holds sub-categories or records, a state conflict whose
            // names carry no CONFLICT / ALREADY token for the generic arms.
            "KBCATEGORY_IN_USE" or "DOWNLOAD_CATEGORY_IN_USE" or "PREDEFINED_REPLY_CATEGORY_IN_USE" or "CLIENT_GROUP_IN_USE"
                => new(409, "Conflict"),
            // Exact rows: the rate source is down (a dependency, so 503 with Retry-After), or it
            // quotes nothing against the configured base (the deployment's state, a conflict).
            "EXCHANGE_RATE_SOURCE_UNAVAILABLE" => new(503, "Service Unavailable"),
            "EXCHANGE_RATE_BASE_NOT_QUOTED" => new(409, "Conflict"),
            // Exact rows: only a failed fulfilment record may be retried, so the record's state stands
            // in the way (a conflict); a fulfilment plugin that cannot advise on a refund is a
            // dependency that did not answer (503 with Retry-After). Neither name carries a token.
            "FULFILMENT_RECORD_NOT_RETRYABLE" => new(409, "Conflict"),
            // Exact row: only a failed accounting event record may be retried; its state stands in the way.
            "ACCOUNTING_EVENT_NOT_RETRYABLE" => new(409, "Conflict"),
            // Exact row: only a failed line of an accepted order may be retried, so the line's state stands in the
            // way (a conflict), and the name carries no CONFLICT / ALREADY token for the generic arms.
            "ORDER_LINE_NOT_RETRYABLE" => new(409, "Conflict"),
            // Exact rows: the line changed under the attempt, or is not in the state a refund needs, so the line's
            // state stands in the way (a conflict), and neither name carries a CONFLICT / ALREADY token.
            "ORDER_LINE_CHANGED" or "ORDER_LINE_NOT_REFUNDABLE" or "ORDER_LINE_REFUND_IN_PROGRESS" => new(409, "Conflict"),
            // Exact row: the line has no claim to release (not a domain renewal, already applied, or not
            // claimed), a state conflict whose name carries no token for the generic arms.
            "RENEWAL_CLAIM_NOT_HELD" => new(409, "Conflict"),
            "FULFILMENT_ADVICE_UNAVAILABLE" => new(503, "Service Unavailable"),
            // Exact row: no invoice PDF render slot came free for the request within the configured
            // wait, the server's capacity rather than the request (503 with Retry-After), and the name
            // carries no token for it.
            "INVOICE_PDF_RENDER_BUSY" => new(503, "Service Unavailable"),
            // Exact row: the identity plugin that decides which client a caller acts for failed or timed
            // out, or two are enabled; a dependency that did not answer (503 with Retry-After), and the
            // name carries no token for it.
            "IDENTITY_PLUGIN_UNAVAILABLE" => new(503, "Service Unavailable"),
            var code when code.Contains("UNAUTHORIZED", StringComparison.Ordinal) => new(401, "Unauthorized"),
            var code when code.Contains("FORBIDDEN", StringComparison.Ordinal) => new(403, "Forbidden"),
            var code when code.Contains("ACCESS_DENIED", StringComparison.Ordinal) => new(403, "Forbidden"),
            var code when code.Contains("NOT_FOUND", StringComparison.Ordinal) => new(404, "Not Found"),
            var code when code.Contains("CONFLICT", StringComparison.Ordinal) => new(409, "Conflict"),
            var code when code.Contains("ALREADY", StringComparison.Ordinal) => new(409, "Conflict"),
            var code when code.EndsWith("_EXISTS", StringComparison.Ordinal) => new(409, "Conflict"),
            var code when code.Contains("VALIDATION", StringComparison.Ordinal) => new(422, "Validation Failed"),
            var code when code.Contains("RATE_LIMIT", StringComparison.Ordinal) => new(429, "Too Many Requests"),
            var code when code.EndsWith("_LOCKED", StringComparison.Ordinal) => new(423, "Locked"),
            var code when code.EndsWith("_UPSTREAM_FAILED", StringComparison.Ordinal) => new(502, "Bad Gateway"),
            // hostpanel's three suffix rows: the frontends branch on these codes, so the table
            // maps their suffixes to statuses rather than the codes carrying a status token.
            var code when code.EndsWith("_SEND_FAILED", StringComparison.Ordinal) => new(502, "Bad Gateway"),
            var code when code.EndsWith("_TOO_LARGE", StringComparison.Ordinal) => new(413, "Content Too Large"),
            var code when code.EndsWith("_TOKEN_INVALID", StringComparison.Ordinal) => new(403, "Forbidden"),
            var code when code.Contains("UNEXPECTED", StringComparison.Ordinal) => new(500, "Unexpected Error"),
            var code when code.Contains("SERVICE_UNAVAILABLE", StringComparison.Ordinal)
                => new(503, "Service Unavailable"),
            var code when code.Contains("TIMEOUT", StringComparison.Ordinal) => new(503, "Service Unavailable"),
            var code when code.EndsWith("_NOT_CONFIGURED", StringComparison.Ordinal)
                => new(503, "Service Unavailable"),
            _ => new(400, "Bad Request"),
        };
    }
}
