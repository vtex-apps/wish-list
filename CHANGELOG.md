# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](http://keepachangelog.com/en/1.0.0/)
and this project adheres to [Semantic Versioning](http://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Security

- The `wishlist` Master Data schema has no public fields: `publicRead`, `publicWrite` and `publicFilter` are empty and `allowGetAll` is off. The app reads and writes the entity with its own token, so the storefront does not need anonymous access. The schema is account-wide: the first request that reaches Master Data through this version on any workspace, including a non-master one, applies it (each pod verifies once per hour), and creates it with no public fields when it is missing. The schema is the same as on the 1.x line.

### Changed

- **Breaking behaviour:** themes, mobile apps, scripts or other apps that read or write the `wishlist` Master Data entity directly with `_schema=wishlist`, without authentication or with a shopper (storefront) token, receive `403`. They must use this app's GraphQL API, or call Master Data from a backend with an app key/token that has Master Data permissions. The app's own reads and writes are not affected.
- Rolling back the app does not make the schema public again; an account that needs the previous schema must have it restored with a manual schema `PUT`. Rolling back to 0.3.0 is safe: it leaves a more private schema as is. Rolling back to 0.2.3 or older is not: it cannot change the schema (it lacks the `POWER_USER_DS` policy), but it removes the authorization fix.
- Before the rollout, check that no 1.x version without the authorization fix (1.20.1, 1.19.5 or older, which run the 1.19.4 code) is installed or linked on any workspace of the target accounts, and do not keep one after the upgrade: it applies its public schema whenever the stored schema differs, which makes `email`, `ListItemsWrapper` and `id` public again if Master Data accepts the `PUT`.

## [0.3.0] - 2026-11-24

### Security

- Fix broken access control (VSC-1265312) on the GraphQL queries and mutations. Callers are now identified from their VTEX ID token and authorized per request.
  - `viewList`, `viewLists`, `checkList`, `listNames`, `addToList` and `removeFromList`: only the owner of the list (the `shopperId` must match the email, the user id or the customer id of the shopper token) or an admin (token validated in VTEX ID and granted in License Manager) may access them. The customer id covers accounts with email rectification, where the Profile System id of the shopper is the token's customer id instead of the VTEX ID user id. On a B2B representative token (`isRepresentative: true`) the customer id is the contract id shared by the organization unit, so it is not accepted. A token issued on behalf of a customer (assisted sales, with an `act` claim) carries the customer's own email, user id and customer id, so it acts as that customer.
  - Personal data (shopper ids and emails) and Master Data response bodies are no longer written to logs.

### Fixed

- Schema verification no longer runs in the repository constructor nor sends a `GET` and a `PUT` to Master Data on every request. The schema is compared by content (field names, `v-indexed`, and a `v-security` that must be at least as private as the app's), the result is cached per account for one hour, a missing schema is created, the schema `PUT` is retried on `429`/`423`/`5xx` and the schema is read back to confirm it, also after a `304` from the `PUT`. A transient failure (`429`/`423`/`5xx`, a network error, a `401`/`403` on the read, or a failed read back after a successful `PUT`) is retried after one minute; a schema the app cannot change (`PUT` rejected, or read back with different content) is left alone for one hour. The schema content is unchanged (making it private is tracked in STR-1393); the app never makes a field public again on an account where it is already more private, for example after the Master Data PII campaign.
- Added the `POWER_USER_DS` policy, required to apply the Master Data schema, and removed the unused `bnb.data.bl.uk` and `nuget.org` outbound policies.
- The wishlist button no longer stays loading when a wishlist request returns an error (for example an expired session).
- A shopper accessing their own list is authorized with a single VTEX ID call; the admin check (VTEX ID + License Manager) only runs when the caller is not the owner of the list.
- `listNames` and the mutations are marked as private in the GraphQL cache, and `viewList`/`viewLists` are no longer cached by the browser, so a list is not served stale after `addToList`/`removeFromList`.
- `viewList` no longer fails with a null reference when the requested list does not exist, and `viewLists`/`listNames` no longer fail for a shopper who never used the wishlist or for an empty list entry.
- The caller's identity (VTEX ID) and the admin check (VTEX ID + License Manager) are resolved once per HTTP request and shared by every GraphQL field in it, so a query with several fields or aliases does not repeat these calls.
- Calls to VTEX ID and License Manager time out after 6 seconds (instead of the 100 s HttpClient default) and the request is denied, so a slow dependency does not hold the request.
- The `shopperId` argument is trimmed once, so the value that is authorized is the same value used to read and write the list.

### Changed

- **Breaking behaviour:** non-admin users can only access their own lists. Call-center/impersonation operators that use their own token can no longer manage a customer's list unless they are admins (an assisted-sales token issued on behalf of the customer acts as that customer). A denied call returns `Unauthorized` when no valid VTEX ID token is present, and `Forbidden` when the token is valid but does not own the list or is not granted in License Manager.
- The Master Data schema is account-wide: the first authorized request that reaches Master Data through this version on any workspace, including a non-master one, creates the schema when it is missing and applies the app's schema when the stored one is more public than the app's (each pod verifies once per hour). The schema security is the same as in 0.2.3 and 1.19.x; making it private is tracked in STR-1393. Rolling back to 0.2.3 or older removes the authorization checks again, so a problem after the upgrade must be handled with a forward fix, not a rollback. Before the rollout, check which versions are installed or linked on each target account, do not keep older versions on any workspace after the upgrade, and run pilots per account, not per workspace.
- A list saved with `public: true` is not readable by other shoppers through the API; `public` is kept as data only.

## [0.2.3] - 2020-07-14

### Fixed

- Performance issue

## [0.2.2] - 2020-07-14

### Removed

- Old file from the listing page that now is a context

### Fixed

- CSS Handles definition moved out of the main component

## [0.2.1] - 2020-06-25

### Fixed

- `/wishlist` page not forcing login

## [0.2.0] - 2020-06-05

### Changed

- Now the `/wishlist` route uses the `blocks` structure

### Updated

- Documentation with new blocks info

## [0.1.4] - 2020-06-05

## [0.1.3] - 2020-06-01

### Fixed

- Session Loading

## [0.1.2] - 2020-05-29

### Updated

- Verify database schema
- Remove duplicate documents

## [0.1.1] - 2020-05-28

### Updated

- Spanish translation with different keys

### Fixed

- Icon loading for non-authenticated users

## [0.1.0] - 2020-05-28

### Added

- Initial stable release
- Added Changelog
- Added Docs
