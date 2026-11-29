/**
 * Endpoints behind the tax rules store: the paged rule list, the read of one rule and the create, update and delete of one rule.
 *
 * No state lives here; every function rejects with an `ApiError` carrying the problem+json body.
 */

import { buildQuery, useApi } from '@/composables/useApi'
import type { PaginatedList } from '@/types/paginatedlist'
import { ApiPath } from '@/lib/apiPaths'
import { HttpMethod } from '@/types/http'
import type { SaveTaxRulePayload, TaxRuleDto, TaxRuleFilter } from '@/types/taxrule'

/**
 * Endpoint functions for `/admin/tax-rules`.
 *
 * @returns One typed function per endpoint.
 */
export const useTaxRulesApi = () => {
  const { request } = useApi()

  /**
   * Lists tax rules, one page.
   *
   * @param filter - Page, page size, search and enabled state.
   * @returns The page and the total count.
   */
  const listTaxRules = (filter: TaxRuleFilter): Promise<PaginatedList<TaxRuleDto>> =>
    request<PaginatedList<TaxRuleDto>>(
      `${ApiPath.AdminTaxRules}${buildQuery({
        page: filter.page,
        pageSize: filter.pageSize,
        search: filter.search,
        enabled: filter.enabled,
      })}`,
    )

  /**
   * Reads one tax rule.
   *
   * @param id - The rule's id.
   * @returns The rule.
   */
  const getTaxRule = (id: number): Promise<TaxRuleDto> => request<TaxRuleDto>(`${ApiPath.AdminTaxRules}/${id}`)

  /**
   * Creates a tax rule for a country, or for one region of it.
   *
   * @param payload - The rule's name, country, region, rate and switch.
   * @returns The new rule's id.
   */
  const createTaxRule = (payload: SaveTaxRulePayload): Promise<number> =>
    request<number>(ApiPath.AdminTaxRules, { method: HttpMethod.Post, body: JSON.stringify(payload) })

  /**
   * Replaces a tax rule's fields.
   *
   * @param id - The rule's id.
   * @param payload - The rule's new fields.
   * @returns Nothing; the API answers 204.
   */
  const updateTaxRule = (id: number, payload: SaveTaxRulePayload): Promise<void> =>
    request<void>(`${ApiPath.AdminTaxRules}/${id}`, { method: HttpMethod.Put, body: JSON.stringify(payload) })

  /**
   * Deletes a tax rule; invoices already issued keep the rate they were taxed at.
   *
   * @param id - The rule's id.
   * @returns Nothing; the API answers 204.
   */
  const deleteTaxRule = (id: number): Promise<void> =>
    request<void>(`${ApiPath.AdminTaxRules}/${id}`, { method: HttpMethod.Delete })

  return { listTaxRules, getTaxRule, createTaxRule, updateTaxRule, deleteTaxRule }
}
