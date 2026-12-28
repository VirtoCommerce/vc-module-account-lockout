import type { GlobalFilterConfig } from "@vc-shell/framework";
import { ref } from "vue";
import { accountLockoutApi, type Option } from "./api";

export function useUserFilterOptions() {
  const userTypes = ref<Option[]>([]);
  const stores = ref<Option[]>([]);

  accountLockoutApi.getUserTypes().then((x) => (userTypes.value = x));
  accountLockoutApi.getStores().then((x) => (stores.value = x));

  const userFilters = (t: (key: string) => string): GlobalFilterConfig[] => [
    { id: "userType", label: t("ACCOUNT_LOCKOUT.FIELDS.USER_TYPE"), filter: { options: userTypes.value } },
    { id: "storeId", label: t("ACCOUNT_LOCKOUT.FIELDS.STORE"), filter: { options: stores.value } },
  ];

  return { userFilters };
}

export function firstValue(value: unknown): string | undefined {
  return (Array.isArray(value) ? value[0] : (value as string)) || undefined;
}
