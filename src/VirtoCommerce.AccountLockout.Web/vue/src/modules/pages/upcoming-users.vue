<template>
  <VcBlade
    :title="$t('ACCOUNT_LOCKOUT.UPCOMING.TITLE')"
    :subtitle="$t('ACCOUNT_LOCKOUT.UPCOMING.SUBTITLE')"
    :toolbar-items="toolbar"
    :loading="loading"
    width="50%"
  >
    <VcDataTable
      :items="items"
      :total-count="totalCount"
      :pagination="pagination"
      search-bar
      :state-key="STATE_KEY"
      :active-item-id="activeUserId"
      :show-all-columns="!activeUserId"
      :global-filters="globalFilters"
      :empty-state="{ icon: 'lucide-hourglass', title: $t('ACCOUNT_LOCKOUT.UPCOMING.EMPTY') }"
      @row-click="(e: { data: InactiveUser }) => openUser(e.data.userId)"
      @pagination-click="pagination.goToPage"
      @filter="onFilter"
    >
      <VcColumn id="userName" :title="$t('ACCOUNT_LOCKOUT.FIELDS.USER_NAME')" mobile-role="title" always-visible />
      <VcColumn id="email" :title="$t('ACCOUNT_LOCKOUT.FIELDS.EMAIL')" mobile-role="field" />
      <VcColumn id="userType" :title="$t('ACCOUNT_LOCKOUT.FIELDS.USER_TYPE')" mobile-role="field" />
      <VcColumn id="storeId" :title="$t('ACCOUNT_LOCKOUT.FIELDS.STORE')" />
      <VcColumn id="inactiveSince" :title="$t('ACCOUNT_LOCKOUT.FIELDS.INACTIVE_SINCE')" type="datetime" />
      <VcColumn id="expectedLockDate" :title="$t('ACCOUNT_LOCKOUT.FIELDS.LOCK_DATE')" type="datetime" mobile-role="field" always-visible />
      <VcColumn id="mode" :title="$t('ACCOUNT_LOCKOUT.FIELDS.MODE')" mobile-role="field" />
    </VcDataTable>
  </VcBlade>
</template>

<script setup lang="ts">
import type { IBladeToolbar } from "@vc-shell/framework";
import { VcBlade, VcColumn, VcDataTable } from "@vc-shell/framework/ui";
import { computed, ref } from "vue";
import { useI18n } from "vue-i18n";
import { accountLockoutApi, type InactiveUser } from "../api";
import { firstValue, useUserFilterOptions } from "../filters";
import { useInactiveUsers, useUserDetails } from "../users";

defineBlade({
  name: "AccountLockoutUpcomingUsers",
  permissions: ["account-lockout:read"],
});

const STATE_KEY = "ACCOUNT_LOCKOUT_UPCOMING";
const WITHIN_DAYS = [1, 3, 7, 14, 30];

const { t } = useI18n({ useScope: "global" });
const { userFilters } = useUserFilterOptions();
const { items, totalCount, pagination, loading, load, applyCriteria } = useInactiveUsers(STATE_KEY, accountLockoutApi.searchUpcoming);
const { activeUserId, openUser } = useUserDetails();

const globalFilters = computed(() => [
  {
    id: "lockWithinDays",
    label: t("ACCOUNT_LOCKOUT.FIELDS.WITHIN_DAYS"),
    filter: { options: WITHIN_DAYS.map((x) => ({ value: String(x), label: t("ACCOUNT_LOCKOUT.UPCOMING.WITHIN", { count: x }) })) },
  },
  ...userFilters(t),
]);

function onFilter(event: { filters: Record<string, unknown> }) {
  const withinDays = firstValue(event.filters.lockWithinDays);
  applyCriteria({
    lockWithinDays: withinDays ? Number(withinDays) : undefined,
    userType: firstValue(event.filters.userType),
    storeId: firstValue(event.filters.storeId),
  });
}

const toolbar = ref<IBladeToolbar[]>([
  { id: "refresh", title: t("ACCOUNT_LOCKOUT.TOOLBAR.REFRESH"), icon: "lucide-refresh-cw", clickHandler: () => load() },
]);
</script>
