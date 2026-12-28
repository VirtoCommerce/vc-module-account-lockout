<template>
  <VcBlade
    :title="$t('ACCOUNT_LOCKOUT.JOURNAL.TITLE')"
    :subtitle="$t('ACCOUNT_LOCKOUT.JOURNAL.SUBTITLE')"
    :toolbar-items="toolbar"
    :loading="loading"
    width="50%"
  >
    <VcDataTable
      v-model:search-value="searchValue"
      v-model:sort-field="sortField"
      v-model:sort-order="sortOrder"
      :items="items"
      :total-count="totalCount"
      :pagination="pagination"
      :searchable="true"
      :search-placeholder="$t('ACCOUNT_LOCKOUT.JOURNAL.SEARCH')"
      search-bar
      :state-key="STATE_KEY"
      :active-item-id="activeUserId"
      :global-filters="globalFilters"
      :empty-state="{ icon: 'lucide-scroll-text', title: $t('ACCOUNT_LOCKOUT.JOURNAL.EMPTY') }"
      @row-click="(e: { data: LockoutJournalEntry }) => openUser(e.data.userId)"
      @pagination-click="pagination.goToPage"
      @filter="onFilter"
    >
      <VcColumn id="eventDate" :title="$t('ACCOUNT_LOCKOUT.FIELDS.EVENT_DATE')" type="datetime" mobile-role="title" sortable always-visible />
      <VcColumn id="eventType" :title="$t('ACCOUNT_LOCKOUT.FIELDS.EVENT_TYPE')" mobile-role="status" sortable always-visible>
        <template #body="{ data }">{{ $t(`ACCOUNT_LOCKOUT.EVENT_TYPES.${data.eventType}`) }}</template>
      </VcColumn>
      <VcColumn id="userId" :title="$t('ACCOUNT_LOCKOUT.FIELDS.USER_ID')" mobile-role="field" sortable />
      <VcColumn id="userType" :title="$t('ACCOUNT_LOCKOUT.FIELDS.USER_TYPE')" sortable />
      <VcColumn id="storeId" :title="$t('ACCOUNT_LOCKOUT.FIELDS.STORE')" sortable />
      <VcColumn id="policyDays" :title="$t('ACCOUNT_LOCKOUT.FIELDS.POLICY_DAYS')" type="number" />
      <VcColumn id="initiator" :title="$t('ACCOUNT_LOCKOUT.FIELDS.INITIATOR')" sortable />
      <VcColumn id="details" :title="$t('ACCOUNT_LOCKOUT.FIELDS.DETAILS')" />
    </VcDataTable>
  </VcBlade>
</template>

<script setup lang="ts">
import {
  notification,
  useAsync,
  useDataTablePagination,
  useDataTableSort,
  useFunctions,
  useTableSearch,
  type IBladeToolbar,
} from "@vc-shell/framework";
import { VcBlade, VcColumn, VcDataTable } from "@vc-shell/framework/ui";
import { computed, ref, watch } from "vue";
import { useI18n } from "vue-i18n";
import { accountLockoutApi, EVENT_TYPES, type LockoutJournalEntry, type LockoutJournalEventType } from "../api";
import { firstValue, useUserFilterOptions } from "../filters";
import { useUserDetails } from "../users";

defineBlade({
  name: "AccountLockoutJournal",
  permissions: ["account-lockout:read"],
});

const STATE_KEY = "ACCOUNT_LOCKOUT_JOURNAL";
const PAGE_SIZE = 50;

const { t } = useI18n({ useScope: "global" });
const { debounce } = useFunctions();
const { userFilters } = useUserFilterOptions();

const items = ref<LockoutJournalEntry[]>([]);
const totalCount = ref(0);
const { activeUserId, openUser } = useUserDetails();
const filters = ref<{ eventTypes?: LockoutJournalEventType[]; userType?: string; storeId?: string }>({});

const { sortField, sortOrder, sortExpression } = useDataTableSort({
  stateKey: STATE_KEY,
  initialField: "eventDate",
  initialDirection: "DESC",
});
const { searchValue } = useTableSearch({ stateKey: STATE_KEY });
const pagination = useDataTablePagination({ stateKey: STATE_KEY, pageSize: PAGE_SIZE, totalCount });

const { loading, action: load } = useAsync(async () => {
  try {
    const result = await accountLockoutApi.searchJournal({
      ...filters.value,
      userId: searchValue.value?.trim() || undefined,
      sort: sortExpression.value,
      skip: pagination.skip,
      take: PAGE_SIZE,
    });
    items.value = result.results ?? [];
    totalCount.value = result.totalCount ?? 0;
  } catch (error) {
    notification.error(t("ACCOUNT_LOCKOUT.ALERTS.LOAD_FAILED", { message: (error as Error).message }));
  }
});

const globalFilters = computed(() => [
  {
    id: "eventTypes",
    label: t("ACCOUNT_LOCKOUT.FIELDS.EVENT_TYPE"),
    filter: { options: EVENT_TYPES.map((x) => ({ value: x, label: t(`ACCOUNT_LOCKOUT.EVENT_TYPES.${x}`) })), multiple: true },
  },
  ...userFilters(t),
]);

function onFilter(event: { filters: Record<string, unknown> }) {
  const eventTypes = event.filters.eventTypes;
  filters.value = {
    eventTypes: eventTypes ? ([] as LockoutJournalEventType[]).concat(eventTypes as LockoutJournalEventType | LockoutJournalEventType[]) : undefined,
    userType: firstValue(event.filters.userType),
    storeId: firstValue(event.filters.storeId),
  };
  if (pagination.skip) pagination.setPage(1);
  else load();
}

load();
watch(searchValue, () => pagination.setPage(1));
watch([sortExpression, searchValue, () => pagination.skip], debounce(load, 300));

const toolbar = ref<IBladeToolbar[]>([
  { id: "refresh", title: t("ACCOUNT_LOCKOUT.TOOLBAR.REFRESH"), icon: "lucide-refresh-cw", clickHandler: () => load() },
]);
</script>
