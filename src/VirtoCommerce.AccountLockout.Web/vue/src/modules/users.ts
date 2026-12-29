import { notification, useAsync, useBlade, useDataTablePagination, useFunctions } from "@vc-shell/framework";
import { ref, watch } from "vue";
import { useI18n } from "vue-i18n";
import type { InactiveUser, InactiveUserSearchCriteria, SearchResult } from "./api";

export const PAGE_SIZE = 20;

export function useInactiveUsers(stateKey: string, search: (criteria: InactiveUserSearchCriteria) => Promise<SearchResult<InactiveUser>>) {
  const { t } = useI18n({ useScope: "global" });
  const { debounce } = useFunctions();

  const items = ref<InactiveUser[]>([]);
  const totalCount = ref(0);
  const criteria = ref<Omit<InactiveUserSearchCriteria, "skip" | "take">>({});
  const pagination = useDataTablePagination({ stateKey, pageSize: PAGE_SIZE, totalCount });

  const { loading, action: load } = useAsync(async () => {
    try {
      const result = await search({ ...criteria.value, skip: pagination.skip, take: PAGE_SIZE });
      items.value = result.results ?? [];
      totalCount.value = result.totalCount ?? 0;
    } catch (error) {
      notification.error(t("ACCOUNT_LOCKOUT.ALERTS.LOAD_FAILED", { message: (error as Error).message }));
    }
  });

  function applyCriteria(value: Omit<InactiveUserSearchCriteria, "skip" | "take">) {
    criteria.value = value;
    if (pagination.skip) pagination.setPage(1);
    else load();
  }

  load();
  watch(() => pagination.skip, debounce(load, 300));

  return { items, totalCount, pagination, loading, load, applyCriteria };
}

export function useUserDetails() {
  const { openBlade } = useBlade();
  const activeUserId = ref<string>();

  function openUser(userId: string) {
    openBlade({
      name: "PlatformSecurityUserDetails",
      param: userId,
      onOpen: () => (activeUserId.value = userId),
      onClose: () => (activeUserId.value = undefined),
    });
  }

  function openUserOfRow(event: { data: { userId: string } }) {
    openUser(event.data.userId);
  }

  return { activeUserId, openUserOfRow };
}
