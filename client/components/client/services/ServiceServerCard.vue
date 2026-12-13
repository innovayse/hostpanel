<template>
  <UiBlock class="flex flex-col gap-4" data-testid="service-server">
    <UiBlock
      v-if="showUsage && service.usage && (hasUsageLimit(service.usage.diskLimitMb) || hasUsageLimit(service.usage.bandwidthLimitMb))"
      class="grid grid-cols-1 gap-4 sm:grid-cols-2"
      data-testid="service-usage"
    >
      <ClientServicesUsageBar
        v-if="hasUsageLimit(service.usage.diskLimitMb)"
        :label="$t('client.services.disk')"
        :used-mb="service.usage.diskUsedMb"
        :limit-mb="service.usage.diskLimitMb"
      />
      <ClientServicesUsageBar
        v-if="hasUsageLimit(service.usage.bandwidthLimitMb)"
        :label="$t('client.services.bandwidth')"
        :used-mb="service.usage.bandwidthUsedMb"
        :limit-mb="service.usage.bandwidthLimitMb"
        tone="secondary"
      />
    </UiBlock>

    <UiCard padding="none" class="overflow-hidden">
      <UiBlock class="flex items-center justify-between gap-3 border-b border-border px-5 py-4">
        <UiBlock class="flex items-center gap-3">
          <UiBlock as="span" class="grid h-9 w-9 place-items-center rounded-control bg-primary-500/10 text-text-accent">
            <Server :size="18" :stroke-width="2" />
          </UiBlock>
          <UiHeading :level="3" size="bare" class="text-base font-semibold text-text-primary">{{ $t('client.services.serverInfo') }}</UiHeading>
        </UiBlock>
        <UiStack v-if="service.domain" direction="row" gap="xs" wrap>
          <UiButton :href="websiteUrl(service.domain)" target="_blank" rel="noopener noreferrer" variant="ghost" size="sm" data-testid="service-visit-website">
            <Globe :size="15" :stroke-width="2" class="mr-1.5" />
            {{ $t('client.services.visitWebsite') }}
          </UiButton>
          <UiButton :to="CLIENT_DOMAINS_PATH" variant="ghost" size="sm" data-testid="service-manage-domain">
            <Settings :size="15" :stroke-width="2" class="mr-1.5" />
            {{ $t('common.manage') }}
          </UiButton>
        </UiStack>
      </UiBlock>

      <dl class="divide-y divide-border">
        <UiBlock v-for="row in rows" :key="row.key" class="flex items-start justify-between gap-4 px-5 py-3">
          <dt class="text-sm text-text-secondary">{{ row.label }}</dt>
          <dd :class="['min-w-0 text-right text-sm font-medium text-text-primary', row.mono ? 'break-all font-mono text-[13px]' : '']">
            <template v-if="row.lines.length">
              <UiBlock v-for="line in row.lines" :key="line" as="span" class="block">{{ line }}</UiBlock>
            </template>
            <template v-else>{{ EMPTY_DATE }}</template>
          </dd>
        </UiBlock>
      </dl>

      <UiBlock v-if="hostingInfo.ssl" class="border-t border-border px-5 py-4" data-testid="service-ssl">
        <UiBlock class="mb-3 flex items-center gap-2.5">
          <UiBlock as="span" :class="['grid h-8 w-8 place-items-center rounded-control', hostingInfo.ssl.valid ? 'bg-tint-green text-status-green' : 'bg-tint-red text-status-red']">
            <ShieldCheck v-if="hostingInfo.ssl.valid" :size="16" :stroke-width="2" />
            <ShieldX v-else :size="16" :stroke-width="2" />
          </UiBlock>
          <UiHeading :level="4" size="bare" class="text-sm font-semibold text-text-primary">{{ $t('client.services.sslInfo') }}</UiHeading>
          <UiBadge :variant="hostingInfo.ssl.valid ? 'success' : 'danger'" size="sm" rounded class="ml-auto">
            {{ hostingInfo.ssl.valid ? $t('client.services.sslValid') : $t('client.services.sslInvalid') }}
          </UiBadge>
        </UiBlock>
        <dl class="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <UiDescriptionItem :label="$t('client.services.sslIssuer')" :value="hostingInfo.ssl.issuer || null" />
          <UiDescriptionItem :label="$t('client.services.sslStartDate')" :value="formatDate(hostingInfo.ssl.startDate)" />
          <UiDescriptionItem :label="$t('client.services.sslExpiryDate')" :value="formatDate(hostingInfo.ssl.expiryDate)" />
        </dl>
      </UiBlock>
      <UiBlock v-else-if="service.domain" class="border-t border-border px-5 py-4">
        <UiText size="sm" tone="subtle" class="flex items-center gap-2" data-testid="service-ssl-missing">
          <ShieldAlert :size="16" :stroke-width="2" class="text-status-yellow" />
          {{ $t('client.services.sslNotDetected') }}
        </UiText>
      </UiBlock>
    </UiCard>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * ServiceServerCard: the metric tiles of a service's disk and bandwidth use (each shown when the server reported a limit
 * for it; their figures count up and their bars grow as they appear), then a card with the server, IP, control-panel
 * user and nameservers as a quiet list, the SSL certificate with a coloured shield (or a warning that none was found),
 * and links to the website and the domain page in its header.
 */
import { computed } from 'vue'
import { Globe, Server, Settings, ShieldAlert, ShieldCheck, ShieldX } from 'lucide-vue-next'
import { CLIENT_DOMAINS_PATH } from '~/constants/clientRoutes'
import type { HostingInfo } from '~/types/hostinginfo'
import type { ClientService } from '~/types/clientservice'
import { websiteUrl } from '~/utils/controlPanel'
import { EMPTY_DATE, formatDate } from '~/utils/formatDate'
import { hasUsageLimit } from '~/utils/serviceUsage'

/** Props of ServiceServerCard. */
interface Props {
  /** The service being shown. */
  service: ClientService
  /** The service's nameservers and certificate. */
  hostingInfo: HostingInfo
  /** Whether the quota tiles are drawn above the card; the service page draws them in its own metric row instead. */
  showUsage?: boolean
}

/** One row of the server list. */
interface Row {
  /** Stable key. */
  key: string
  /** The translated label. */
  label: string
  /** The value, one entry per line; empty shows a dash. */
  lines: string[]
  /** Whether the value is set in the monospace face. */
  mono?: boolean
}

/** The props. */
const props = withDefaults(defineProps<Props>(), {
  showUsage: true,
})

/** Translates a key into the active locale. */
const { t } = useI18n()

/** The rows of the list; the nameservers only when the service has any. */
const rows = computed<Row[]>(() => {
  const list: Row[] = [
    { key: 'server', label: t('client.services.server'), lines: props.service.server?.name ? [props.service.server.name] : [] },
    { key: 'ip', label: t('client.services.ipAddress'), lines: props.service.server?.ipAddress ? [props.service.server.ipAddress] : [], mono: true },
    { key: 'username', label: t('client.services.username'), lines: props.service.username ? [props.service.username] : [], mono: true },
  ]
  if (props.hostingInfo.nameservers.length) {
    list.push({ key: 'nameservers', label: t('client.services.nameservers'), lines: props.hostingInfo.nameservers, mono: true })
  }
  return list
})
</script>
