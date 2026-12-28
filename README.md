# Account Lockout

## Overview

The module locks accounts that were inactive longer than a policy allows. It warns the user before the lock, sends a notice after it, keeps a journal of its decisions and shows who is locked and who is next.

- Every user type has its own policy: Administrator, Manager, Customer and any type the installation adds to the platform list of account types. A store can override the policy of a type.
- Activity is the last sign-in date that the platform keeps (`LastLoginDate`). A token refresh and a request with an API key do not count.
- The lock is the platform lock (`LockoutEnd` at the maximum date), set through the platform `IUserLockoutService`, which also ends the user's sessions. An administrator unlocks in the user blade; any unlock starts the period again, also of a user the module did not lock.
- The lists of locked users and upcoming locks and the journal are in the *Account lockout* menu of both the AngularJS admin and the Admin Shell.
- The module replaces the inactivity job of the platform (`AutoAccountLockoutJob`) and takes over its settings from `IdentityOptions:Lockout`.

Dependencies: Notifications, Store.

## Policy

| Setting | Values | Default |
|---|---|---|
| Mode | `Off`; `NotifyOnly`: warnings are sent, nothing is locked; `Lock` | `Lock` |
| Days without sign-in until lock | Positive number | Administrator and Manager 90, other types 365 |
| Warning days | Days before the lock, comma-separated; `none` or empty for no warnings | `7,1` |

The policy settings are registered at start-up for every account type, globally (Settings > Account Lockout) and per store (store settings). A type added later gets its settings after a restart; until then it gets the policy "Other user types". The store mode `Inherit` takes the global policy; otherwise an empty store value takes the global value.

The inactivity period starts at the latest of the last sign-in, the creation of the account and its last unlock by an administrator. A policy whose warning days are not smaller than the days until lock is not applied: the job passes its users over and writes this to the log.

> Installing the module locks, on the first run, every user already past the limit, including users who never signed in and the last administrator. Lower the modes before the first run if that is not wanted. Access of a locked last administrator is returned through the database.

### Settings of the old platform job

When `IdentityOptions:Lockout:AutoAccountsLockoutJobEnabled` is `true`, `CronAutoAccountsLockoutJob` becomes the default of the job schedule. A value saved in the settings wins. The days until lock come from the module defaults per user type: `LockoutMaximumDaysFromLastLogin` and the limit of locks per run are not taken over.

## Job

`AccountLockout.Job` runs daily (`AccountLockout.JobCron`) and can be switched off (`AccountLockout.JobEnabled`). It reads the platform users in pages, warns the users who reached a warning day and locks the users past the limit. A user with lockout disabled is skipped and journalled once.

## Notifications

| Notification | Recipient |
|---|---|
| `StaffInactivityWarningEmailNotification`, `StaffInactivityLockedEmailNotification` | A user without a store |
| `CustomerInactivityWarningEmailNotification`, `CustomerInactivityLockedEmailNotification` | A user of a store; sent with the templates of that store |

Template data: `user_name`, `days_left`, `lock_date`, `store_name`, `store_url`, `contact_email`.

## Web API

| Endpoint | Content |
|---|---|
| `POST api/account-lockout/locked/search` | Users locked for inactivity |
| `POST api/account-lockout/upcoming/search` | Warned users with their lock date |
| `POST api/account-lockout/journal/search` | Journal of warnings, locks, unlocks and skipped users |
| `GET api/account-lockout/users/{userId}/policy` | The policy that applies to a user |

Permissions: `account-lockout:access`, `account-lockout:read`.

## Database Model

| Table | Content |
|---|---|
| `UserInactivityState` | A row per user the module has something to record about: day and date of the last warning, lock by the module, last unlock, skip reason |
| `LockoutJournalEntry` | Append-only journal of the module decisions |

## License

Copyright (c) Virto Solutions LTD.  All rights reserved.

Licensed under the Virto Commerce Open Software License (the "License"); you
may not use this file except in compliance with the License. You may
obtain a copy of the License at

<https://virtocommerce.com/open-source-license>

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or
implied.
