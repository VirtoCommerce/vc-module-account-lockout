# Account Lockout

## Overview

The module locks accounts that were inactive longer than a policy allows. It warns the user before the lock, sends a notice after it, keeps a journal of its decisions and shows who is locked and who is next.

- Every user type has its own policy: Administrator, Manager, Customer and any type the installation adds to the platform list of account types. A store can override the policy of a type. A user with the administrator flag (`IsAdministrator`) takes the Administrator policy whatever the type, as the platform gives such a user the administrator role; a user without a type takes the Customer policy. Types are matched without regard to case.
- Activity is the last sign-in date that the platform keeps (`LastLoginDate`). A token refresh and a request with an API key do not count.
- The lock is the platform lock (`LockoutEnd` at the maximum date), set through the platform `IUserLockoutService`, which also ends the user's sessions. An administrator unlocks in the user blade; any unlock starts the period again, also of a user the module did not lock.
- The lists of locked users and upcoming locks and the journal are in the *Account lockout* menu of both the AngularJS admin and the Admin Shell.
- The module replaces the inactivity job of the platform (`AutoAccountLockoutJob`) and takes over its schedule; see [Settings of the old platform job](#settings-of-the-old-platform-job).

Dependencies: Notifications, Store.

## Policy

| Setting | Values | Default |
|---|---|---|
| Mode | `Off`; `NotifyOnly`: warnings are sent, nothing is locked; `Lock`; for a type the installation added also `Inherit` | `Lock`; `Inherit` for a type the installation added |
| Days without sign-in until lock | From 1 to 36500 | Administrator and Manager 90, Customer and "Other user types" 365 |
| Warning days | Days before the lock, comma-separated; `none` for no warnings | `7,1` |

The policy settings are registered at start-up for every account type, globally (Settings > Account Lockout) and per store (store settings). A type the installation adds takes the policy "Other user types" until its own mode is set, also the one of the store; its settings appear after a restart. A type the installation adds has no defaults of days and warning days: an empty global value takes the value of "Other user types". A built-in type takes its own default in place of an empty value. The store mode `Inherit` takes the global policy; otherwise a store value that was never set takes the global value. A saved store value cannot be emptied again: to return a store to the global policy, set its mode to `Inherit`.

The inactivity period starts at the latest of the last sign-in, the creation of the account and its last unlock by an administrator. A policy whose warning days are not smaller than the days until lock is not applied: the job passes its users over and writes this to the log.

> Installing the module locks, on the first run, every user already past the limit, including users who never signed in and the last administrator. Lower the modes before the first run if that is not wanted. Access of a locked last administrator is returned through the database.

### Settings of the old platform job

Unless `IdentityOptions:Lockout:AutoAccountsLockoutJobEnabled` is `false`, `CronAutoAccountsLockoutJob` becomes the default of the job schedule. The key is read even when it is not set, because the platform file `appsettings.Production.json` switched the old job on. A value saved in the settings wins. The days until lock come from the module defaults per user type: `LockoutMaximumDaysFromLastLogin` and the limit of locks per run are not taken over.

## Job

`AccountLockout.Job` runs daily (`AccountLockout.JobCron`) and can be switched off (`AccountLockout.JobEnabled`). It reads the platform users in pages, warns the users who reached a warning day and locks the users past the limit. A user with lockout disabled is skipped and journalled once. A lock that the platform refuses to save, for example of a user without an e-mail while e-mails must be unique, is skipped with the errors and journalled once; the next runs try again. A user deleted during the run is not locked, and their row of the module is removed. One run works at a time; a lock that a stopped process left unfinished is repeated by the run after the one that finds it. A lock that the platform saved but that ended with an error, for example in a handler of `UserChangedEvent`, is journalled and notified as usual; the module then ends the user's sessions itself and journals when they could not be ended. A warning whose sending failed, also in another handler of `UserInactivityWarnedEvent`, is not marked and is repeated by the next run; a warning whose journal entry failed stays marked and is written to the log. A lock that was not journalled, because the journal entry failed or the process stopped, is journalled by the next run with the date of the lock and the days of the current policy, without a notice.

## Locked users

The list shows the users the module locked who are still locked in the platform. A user unlocked without `UserChangedEvent`, for example by a direct change in the database, drops out of the list at once, but the total of the list without filters still counts them until the next run of the job.

## Upcoming locks

The list shows every user whose period ends between now and the chosen number of days ahead (30 when no filter is set), whether or not a warning was sent: also users without an e-mail and users whose policy has no warnings. The mode column tells who is locked (`Lock`) and who is only warned (`NotifyOnly`). In the mode `NotifyOnly` the list also shows users whose lock date has passed: they stay unlocked. Users whose policy is `Off` or not valid, users with lockout disabled and users in the mode `Lock` whose lock date has passed are not listed: the job locks them at its next run.

## Notifications

| Notification | Recipient |
|---|---|
| `StaffInactivityWarningEmailNotification`, `StaffInactivityLockedEmailNotification` | A user without a store |
| `CustomerInactivityWarningEmailNotification`, `CustomerInactivityLockedEmailNotification` | A user of a store; sent with the templates of that store, from the e-mail of the store when it is set |

Template data: `user_name`, `will_lock`, `days_left`, `lock_date`, `store_name`, `store_url`, `contact_email`. `will_lock` is `false` in the mode `NotifyOnly`: the warning templates then say that the account is not locked automatically.

A notification switched off in the notifications module is not sent, but the job still marks the warning day and journals `WarningSent`: switching it on again does not resend a warning of a day that passed.

## Web API

| Endpoint | Content |
|---|---|
| `POST api/account-lockout/locked/search` | Users locked for inactivity and still locked in the platform; `mode` is empty |
| `POST api/account-lockout/upcoming/search` | Users whose period ends between now and `lockWithinDays` days ahead (30 by default), with the lock date and the mode |
| `POST api/account-lockout/journal/search` | Journal of warnings, locks, unlocks and skipped users |
| `GET api/account-lockout/users/{userId}/policy` | The policy that applies to a user |

Permissions: `account-lockout:access` shows the menu, `account-lockout:read` reads the lists and the journal; a role needs both.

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
