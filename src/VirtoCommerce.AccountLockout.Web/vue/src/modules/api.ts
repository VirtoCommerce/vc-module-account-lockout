async function http<T>(method: string, url: string, body?: unknown): Promise<T> {
  const res = await fetch(url, {
    method,
    credentials: "same-origin",
    headers: body === undefined ? { Accept: "application/json" } : { Accept: "application/json", "Content-Type": "application/json" },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await res.text();
  if (!res.ok) throw new Error(text || `${res.status} ${res.statusText}`);
  return (text ? JSON.parse(text) : undefined) as T;
}

export interface SearchResult<T> {
  totalCount?: number;
  results?: T[];
}

export interface InactiveUser {
  userId: string;
  userName?: string;
  email?: string;
  storeId?: string;
  userType?: string;
  lastLoginDate?: string;
  inactiveSince?: string;
  expectedLockDate?: string;
  lockedDate?: string;
  warningDay?: number;
  mode?: "Off" | "NotifyOnly" | "Lock";
}

export interface InactiveUserSearchCriteria {
  storeId?: string;
  userType?: string;
  lockWithinDays?: number;
  skip: number;
  take: number;
}

export const EVENT_TYPES = ["WarningSent", "Locked", "Unlocked", "Skipped"] as const;
export type LockoutJournalEventType = (typeof EVENT_TYPES)[number];

export interface LockoutJournalEntry {
  id: string;
  userId: string;
  storeId?: string;
  userType?: string;
  eventType: LockoutJournalEventType;
  reason?: string;
  eventDate: string;
  inactiveSince?: string;
  policyDays?: number;
  initiator?: string;
  details?: string;
}

export interface LockoutJournalSearchCriteria {
  userId?: string;
  storeId?: string;
  userType?: string;
  eventTypes?: LockoutJournalEventType[];
  sort?: string;
  skip: number;
  take: number;
}

export interface Option {
  value: string;
  label: string;
}

export const accountLockoutApi = {
  searchLocked: (criteria: InactiveUserSearchCriteria) =>
    http<SearchResult<InactiveUser>>("POST", "/api/account-lockout/locked/search", criteria),
  searchUpcoming: (criteria: InactiveUserSearchCriteria) =>
    http<SearchResult<InactiveUser>>("POST", "/api/account-lockout/upcoming/search", criteria),
  searchJournal: (criteria: LockoutJournalSearchCriteria) =>
    http<SearchResult<LockoutJournalEntry>>("POST", "/api/account-lockout/journal/search", criteria),
  getUserTypes: () =>
    http<{ accountTypes?: { key: string; value?: string }[] }>("GET", "/api/platform/security/accountoptions")
      .then((x): Option[] => (x.accountTypes ?? []).map((t) => ({ value: t.key, label: t.value || t.key })))
      .catch((): Option[] => []),
  getStores: () =>
    http<SearchResult<{ id: string; name?: string }>>("POST", "/api/stores/search", { take: 1000 })
      .then((x): Option[] => (x.results ?? []).map((s) => ({ value: s.id, label: s.name || s.id })))
      .catch((): Option[] => []),
};
