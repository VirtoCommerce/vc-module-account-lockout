<template>
  <VcBlade
    :title="$t('ACCOUNT_LOCKOUT.LOCKED.TITLE')"
    :subtitle="$t('ACCOUNT_LOCKOUT.LOCKED.SUBTITLE')"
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
      :empty-state="{ icon: 'lucide-user-lock', title: $t('ACCOUNT_LOCKOUT.LOCKED.EMPTY') }"
      @row-click="(e: { data: InactiveUser }) => openUser(e.data.userId)"
      @pagination-click="pagination.goToPage"
      @filter="onFilter"
    >
      <VcColumn id="userName" :title="$t('ACCOUNT_LOCKOUT.FIELDS.USER_NAME')" mobile-role="title" always-visible />
      <VcColumn id="email" :title="$t('ACCOUNT_LOCKOUT.FIELDS.EMAIL')" mobile-role="field" />
      <VcColumn id="userType" :title="$t('ACCOUNT_LOCKOUT.FIELDS.USER_TYPE')" mobile-role="field" />
      <VcColumn id="storeId" :title="$t('ACCOUNT_LOCKOUT.FIELDS.STORE')" />
      <VcColumn id="inactiveSince" :title="$t('ACCOUNT_LOCKOUT.FIELDS.INACTIVE_SINCE')" type="datetime" />
      <VcColumn id="lockedDate" :title="$t('ACCOUNT_LOCKOUT.FIELDS.LOCKED_DATE')" type="datetime" mobile-role="field" always-visible />
    </VcDataTable>
  </VcBlade>
</template>

<script setup lang="ts">
import { useBlade, type IBladeToolbar } from "@vc-shell/framework";
import { VcBlade, VcColumn, VcDataTable } from "@vc-shell/framework/ui";
import { computed, ref } from "vue";
import { useI18n } from "vue-i18n";
import { accountLockoutApi, type InactiveUser } from "../api";
import { firstValue, useUserFilterOptions } from "../filters";
import { useInactiveUsers, useUserDetails } from "../users";

defineBlade({
  url: "/account-lockout",
  name: "AccountLockoutLockedUsers",
  isWorkspace: true,
  permissions: ["account-lockout:read"],
  menuItem: {
    title: "ACCOUNT_LOCKOUT.MENU.TITLE",
    icon: "lucide-user-lock",
    priority: 100,
  },
});

const STATE_KEY = "ACCOUNT_LOCKOUT_LOCKED";

const { t } = useI18n({ useScope: "global" });
const { openBlade } = useBlade();
const { userFilters } = useUserFilterOptions();
const { items, totalCount, pagination, loading, load, applyCriteria } = useInactiveUsers(STATE_KEY, accountLockoutApi.searchLocked);
const { activeUserId, openUser } = useUserDetails();

const globalFilters = computed(() => userFilters(t));

function onFilter(event: { filters: Record<string, unknown> }) {
  applyCriteria({ userType: firstValue(event.filters.userType), storeId: firstValue(event.filters.storeId) });
}

const toolbar = ref<IBladeToolbar[]>([
  { id: "refresh", title: t("ACCOUNT_LOCKOUT.TOOLBAR.REFRESH"), icon: "lucide-refresh-cw", clickHandler: () => load() },
  {
    id: "upcoming",
    title: t("ACCOUNT_LOCKOUT.TOOLBAR.UPCOMING"),
    icon: "lucide-hourglass",
    clickHandler: () => openBlade({ name: "AccountLockoutUpcomingUsers" }),
  },
  {
    id: "journal",
    title: t("ACCOUNT_LOCKOUT.TOOLBAR.JOURNAL"),
    icon: "lucide-scroll-text",
    clickHandler: () => openBlade({ name: "AccountLockoutJournal" }),
  },
]);
</script>
