# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](http://keepachangelog.com/en/1.0.0/)
and this project adheres to [Semantic Versioning](http://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed

- Bound the memory used by list exports (`/_v/wishlist/export-lists`, `exportList`, `exportListPaged`), which caused OOM restarts: read Master Data in streamed batches without keeping intermediate copies, stop `exportListPaged` once the requested page is filled, and keep the scroll token per request instead of in a static field shared across requests and accounts.
- Allow only one export per process; a concurrent export gets `429` with `Retry-After` (REST) or `EXPORT_IN_PROGRESS` (GraphQL).
- Propagate request cancellation to the export and stop when Master Data repeats a page.
- **Breaking behaviour:** an export that fails in Master Data no longer returns `200` with partial lists (when an item could not be read) or a generic `500`. REST answers `502` with `code` (`EXPORT_MASTERDATA_ERROR`, `EXPORT_INVALID_RESPONSE` or `EXPORT_NO_PROGRESS`), `message` and `retryable`; GraphQL returns the same `code` with `retryable` in the error data. Network failures and Master Data timeouts are reported as `EXPORT_MASTERDATA_ERROR`.

### Added

- Export metrics (`wishlist_export_*`) and a structured log per export with operation, result, pages, records, bytes and duration.
- Unit tests for the export in `dotnet/WishList.Tests`.

## [1.21.0] - 2026-12-09

### Security

- `exportList`, `exportListPaged`, `listSize` and the `/_v/wishlist/export-lists` route now require the License Manager resource `storefront.wish-list.export` (product Storefront IO, id 147) instead of any admin login. Grant "Export Wish Lists" to the roles and integration logins that export wish lists. Admin access to a single shopper's list is unchanged.

### Changed

- Set `maxReplicas` to 100 in `dotnet/service.json` to give the HPA headroom for Black Friday 2026.
- Set `minReplicas` to 10 (it was unset, so new versions started with 2 pods) to smooth the version switch and the overnight scale-down before Black Friday 2026.
- Raise `memory` from 1024 to 2048 (request 2048 MB, limit ~4.4 GB). Current usage reaches ~2.4 GB per pod, above the 2.2 GB limit that 1024 produces.
- Set the CPU request explicitly to 250m (`cpu.type: shared`, `value: 25`, `scalingPercentage: 95`). Without a `cpu` block the platform derives CPU from `memory`, so raising memory alone would silently move the HPA target from ~0.15 to ~0.28 core.

## [1.20.1] - 2026-11-24

### Changed

- Published from `release/1.19.x` (the 1.19.4 code plus the Black Friday 2026 scaling config: `cpu` 250m, `memory` 2048, `minReplicas` 10, `maxReplicas` 100). It was released as 1.20.1 because the registry does not accept a version lower than 1.20.0. It does not include the 1.20.0 changes below.

## [1.20.0] - 2026-11-24

### Security

- Fix broken access control (VSC-1265312) on GraphQL queries, mutations and the `export-lists` route. Callers are now identified from their VTEX ID token and authorized per request.
  - `viewList`, `viewLists`, `checkList`, `listNames`, `addToList` and `removeFromList`: only the owner of the list (the `shopperId` must match the email, the user id or the customer id of the shopper token) or an admin may access them. The customer id covers accounts with email rectification, where the session `profile.id` that the store sends as `shopperId` is the token's customer id instead of the VTEX ID user id. On a B2B representative token (`isRepresentative: true`) the customer id is the contract id shared by the organization unit, so it is not accepted. A token issued on behalf of a customer (assisted sales, with an `act` claim) carries the customer's own email, user id and customer id, so it acts as that customer.
  - `exportList`, `exportListPaged`, `listSize` and the `/_v/wishlist/export-lists` route are now restricted to admin users (admin token validated in VTEX ID and granted in License Manager).
  - Personal data (shopper ids and emails) is no longer written to logs.

### Fixed

- Schema verification (reworked in 1.19.2) now compares only what the app depends on (field names, `v-indexed`, and a `v-security` that must be at least as private as the app's), creates a missing schema, retries the schema PUT on `429`/`423`/`5xx` and reads the schema back to confirm it, also after a `304` from the PUT. A transient failure (`429`/`423`/`5xx`, a network error, a `401`/`403` on the read, or a failed read back after a successful PUT) is retried after one minute; a schema the app cannot change (PUT rejected, or read back with different content) is left alone for one hour. The schema content is unchanged (making it private is tracked in STR-1393); the app never makes a field public again on an account where it is already more private, for example after the Master Data PII campaign.
- The admin export page no longer breaks when `listSize` is denied.
- A shopper accessing their own list is authorized with a single VTEX ID call; the admin check (VTEX ID + License Manager) only runs when the caller is not the owner of the list.
- `listNames` is marked as private in the GraphQL cache, like the other shopper queries.
- The caller's identity (VTEX ID) and the admin check (VTEX ID + License Manager) are resolved once per HTTP request and shared by every GraphQL field in it, so a query with several fields or aliases does not repeat these calls.
- `viewList` no longer throws when the requested list does not exist, and `listNames` no longer throws for a shopper who never used the wishlist.
- Calls to VTEX ID and License Manager time out after 6 seconds (instead of the 100 s HttpClient default, above the 60 s route timeout) and the request is denied, so a slow dependency does not hold the request until the route times out.
- The `shopperId` argument is trimmed once, so the value that is authorized is the same value used to read and write the list.

### Changed

- **Breaking behaviour:** the `VtexIdclientAutCookie` request header is only accepted for admin access (token validated in VTEX ID and granted in License Manager); it is no longer accepted as a shopper identity.
- **Breaking behaviour:** non-admin users can only access their own lists. Call-center/impersonation operators that use their own token can no longer manage a customer's list unless they are admins (an assisted-sales token issued on behalf of the customer acts as that customer).
- **Breaking behaviour:** export queries and `listSize` now require an admin; other authenticated users receive `Forbidden`.
- A denied call returns `Unauthorized` when no valid VTEX ID token is present, and `Forbidden` when the token is valid but does not own the list or is not granted in License Manager.
- The Master Data schema is account-wide: the first authorized request that reaches Master Data through this version on any workspace, including a non-master one, creates the schema when it is missing and applies the app's schema when the stored one is more public than the app's (each pod verifies once per hour). The schema content is the same as in 1.19.3; making it private is tracked in STR-1393. Rolling back to 1.19.3 or older removes the authorization checks again, so a problem after the upgrade must be handled with a forward fix, not a rollback. Before the rollout, check which versions are installed or linked on each target account, do not keep older versions on any workspace after the upgrade, and run pilots per account, not per workspace.
- A list saved with `public: true` is not readable by other shoppers through the API; `public` is kept as data only.

## [1.19.4] - 2026-11-16

### Changed

- Increase `memory` from 512 to 1024 (1 GB) in `dotnet/service.json` to avoid OOM restarts under load.

## [1.19.3] - 2026-10-27

### Changed

- Increase `memory` from 256 to 512 to avoid OOM restarts: .NET Core 3.0 does not read cgroup v2 limits, so the GC sizes itself by node cores and exceeds the 563 MB limit.

## [1.19.2] - 2026-10-27

### Fixed

- Stop the `VerifySchema` GET/PUT loop on every request, which caused OOM restarts: ignore `v-immediate-indexing` in the comparison, cache the verification per account and remove the blocking call from the constructor.

## [1.19.1] - 2026-02-13

### Fixed

- Updating README.

## [1.19.0] - 2024-12-13

### Added

- Polish translation

## [1.18.4] - 2024-09-26

### Fix

- change redirection method of the login button click event

## [1.18.3] - 2024-09-17

### Fix

- shopperId was email even if account is PII

## [1.18.2] - 2024-08-14

### Fix

- validate shopperID Email or UserID

## [1.18.1] - 2024-08-05

### Added

- validate authToken with shoperId

## [1.18.0] - 2024-05-15

### Added

- Hungarian translations

## [1.17.2] - 2024-05-08

## [1.17.1] - 2024-04-30

## [1.17.0] - 2024-04-18

## [1.16.10] - 2024-04-10

## [1.16.9] - 2024-03-21

## [1.16.9] - 2024-03-21

## [1.16.8] - 2024-03-20

## [1.16.7] - 2024-03-08

## [1.16.6] - 2024-02-29

### Added
- Admin authentication added

## [1.16.5] - 2024-02-21

### Fixed
- Authentication to queries and mutation fixed

### Added
- Authentication yo queries and mutation added

## [1.16.3] - 2024-01-22

## [1.16.2] - 2024-01-10

### Fixed

-Fix null pointer exception

### Fixed

- GA event error due to undefined selectedItem

## [1.16.1] - 2023-04-25
### Fixed
- Updated readme.md according to task LOC-10496.

## [1.16.0] - 2023-03-27

### Added
- German translation.

## [1.15.8] - 2023-02-27

### Fixed
- `skuSpecifications` to empty array if **null**

## [1.15.7] - 2023-02-24

### Fixed

- [ENGINEERS-1127] Standardization of file names for Cypress tests

### Added

- Added export graphql testcase and removed readwishlistdata api


## [1.15.6] - 2023-01-26

### Added

- Added exportList graphql for the download feature

## [1.15.5] - 2023-01-25

### Fixed

- Change export-list Api to private for preventing data leak

### Changed

- Cypress code improvements

## [1.15.4] - 2022-11-23

## [1.15.3] - 2022-11-14

### Fixed

- minimist package updated from 1.2.5 to 1.2.7 due a critical security vulnerability

## [1.15.2] - 2022-10-19

### Fixed

- Fixed lazyload inlist data cause unfavorited item shows favorited without refresh

### Fixed

- Fixed the return url after login to include the search field

### Changed

- GitHub reusable workflow and cy-runner updated to version 2

## [1.15.1] - 2022-09-27

### Fixed

- English, Spanish and Italian translations.

## [1.15.0] - 2022-08-09

### Added

- GraphQL mutation security.
- Logging optimization.

## [1.14.0] - 2022-06-21

### Added

- Thai translation.

## [1.13.2] - 2022-06-10

### Fixed

- Added specificationGroups values for the productsByIdentifier query

## [1.13.1] - 2022-05-10

### Fixed

- Fix custom empty wishlist component display when viewed by users who have yet to interact with the wishlist

## [1.13.0] - 2022-04-29

### Fixed

- Set the shopperId as the required field for GetWishList to prevent empty shopperId passed

## [1.12.2] - 2022-03-31

### Fixed

- Fix updating removed wishlist item in localstorage

## [1.12.1] - 2022-03-29

### Fixed

- Fix function of removing from storefront localstorage wishlist

## [1.12.0] - 2022-03-17

### Added

- Arabic translation.

## [1.11.5] - 2022-03-17

### Fixed

- Set timeout to 60s to avoid proxy time-out error when downloading a large amount of data

### Fixed

- Add immediate indexing to the schema to solve masterdata delay update

## [1.11.4] - 2022-03-15

### Fixed

- Fix VerifySchema invalid header error when VerifySchema called without data entry, using app's authtoken instead of the user's authtoken.

## [1.11.3] - 2022-03-14

### Fixed

- Fix favorited check and stop duplicate item added to same list

## [1.11.2] - 2022-03-02

### Fixed

- Fix products added to wishlist before logging in are not displayed

## [1.11.1] - 2022-03-01

### Added

- Added URL information in README file for the user

## [1.11.0] - 2022-02-25

### Fixed

- Fix the api for downloading all the wishlist records

## [1.10.0] - 2022-01-28

### Added

- Added a property title on the my-account-page.wishlist-page / MyAccountWishlistLink in order to show the back button (ContentWrapper). Also, it needs to remove "flex-layout.row#top" to avoid duplicating the header.
- Quality engineering actions

### Fixed

- Fix on image list on the wish-list page
- Fix on heart button and session storage array

## [1.9.5] - 2022-01-13

- Hotfix when the SKU is unvailable

## [1.9.4] - 2022-01-13

- Bug fixed on adding wishlist with the same product ID, filtering by SKU values

## [1.9.3] - 2021-12-21

### Added

- Add pixel in ProductSummaryWishlist to trigger productClick analytics event

## [1.9.2] - 2021-09-29

### Added

- I18n bg

### Fixed

- I18n ro

## [1.9.1] - 2021-09-28

### Fixed

- I18n en, es, fr, it, ja, ko, nl, pt and ro

## [1.9.0] - 2021-08-31

### Feature

- Add pixel in AddProductBtn and removeProductBtn

## [1.8.4] - 2021-08-31

### Fix

- Add view empty when user has only one product and this product has no inventory

## [1.8.3] - 2021-08-31

## [1.8.2] - 2021-08-18

## [1.8.1] - 2021-08-18

### Changed

- Use context.Vtex.AdminUserAuthToken when creating schema

## [1.8.0] - 2021-08-18

### Added

- Added logging

### Changed

- Wait for VerifySchema to complete

## [1.7.12] - 2021-07-20

### Fixed

- Added policy to fix inability to apply db schema
- Removed Console writes

## [1.7.11] - 2021-06-30

### Feature

- Custom view in case you do not add any produtc to the wish list

## [1.7.10] - 2021-06-10

### Fixed

- Wishlist displays cortect sku variation

## [1.7.9] - 2021-06-08

### Added

- prop `toastURL` to component AddBtn with default value '/account/#wishlist'

## [1.7.8] - 2021-06-08

### Fixed

- Occasionally when trying to remove a product from the wish list it doesn't work.

## [1.7.7] - 2021-06-03

### Fixed

- User logged and then logout, the button is not shown as activated.

## [1.7.6] - 2021-05-28

### Fixed

- Changed search to scroll when getting all records.

## [1.7.5] - 2021-05-27

### Fixed

- Spotprice not showing up
- Error when the component loads before the content exists at the PDP

## [1.7.4] - 2021-05-14

### Fixed

- Cannot remove from Wishlist immediately after adding it

## [1.7.3] - 2021-05-14

### Fixed

- Cannot remove from Wishlist

## [1.7.2] - 2021-05-13

### Fixed

- At PDP, heart stays filled when changing to another product from the shelf

### Added

- No SSR

## [1.7.1] - 2021-05-12

### Fixed

- Disable cache when getting lists

## [1.7.0] - 2021-05-06

## [1.6.2] - 2021-05-06

### Added

- Add ability to download all wishlists from the admin page as an xls file

## [1.6.1] - 2021-04-28

### Fixed

- After checking as wishlisted, you cannot uncheck

## [1.6.0] - 2021-04-23

### Added

- Add product after login

### Fixed

- Products recently added from the shelf don't show up as wishlisted at the PDP

## [1.5.2] - 2021-04-06

### Fixed

- Normalize Title field

## [1.5.1] - 2021-01-25

### Fixed

- Update tooling, lint code
- Adjust GraphQL caching

## [1.5.0] - 2021-01-22

### Fixed

- First product addition with error message
- First `/account/#/wishlist` page load with empty list

### Added

- Message when the Wishlist is empty
- CSS handle `emptyMessage`

## [1.4.2] - 2021-01-22

### Fixed

- Null object check

## [1.4.1] - 2021-01-21

### Fixed

- UrlEncode shopperId

## [1.4.0] - 2021-01-14

### Updated

- Docs
- Plugins dependency to the My Account page

### Added

- Change menu label under My Account page

### Removed

- `plugins.json` from the app

### Fixed

- Blocks configuration not being overwritten by the theme's block

## [1.3.3] - 2020-12-22

### Fixed

- Docs.

## [1.3.2] - 2020-12-22

### Added

- Romanian translation

## [1.3.1] - 2020-12-22

### Added

- Italian translation

## [1.3.0] - 2020-12-21

### Updated

- Message after adding to the wishlist now has a link to the `/account/#wishlist` page

### Fixed

- Missing seller's additional information from GraphQL search

## [1.2.1] - 2020-12-11

### Fixed

- My Account page rendering.

## [1.2.0] - 2020-12-07

### Added

- Added Wishlist menu under My Account

## [1.1.1] - 2020-11-25

### Fixed

- SSR loading old data at the listing page
- Error removing recent added item on the listing page
- Duplicated lists on the same email
- Retry checking existent list

### Added

- Default title on the listing page route

## [1.1.0] - 2020-11-11

### Fixed

- Performance improvements

## [1.0.10] - 2020-11-06

### Fixed

- New terms of use

## [1.0.9] - 2020-11-06

### Updated

- Doc update

## [1.0.8] - 2020-11-06

### Fixed

- `/wishlist` products link not working

## [1.0.7] - 2020-10-14

### Fixed

- Doc review and update

## [1.0.6] - 2020-09-25

### Added

- App Store Assets - new format.

## [1.0.5] - 2020-09-21

- Doc update `peerDependencies`

## [1.0.4] - 2020-09-21

### Added

- `crowdin.yml` config file

## [1.0.3] - 2020-09-16

### Fixed

- App documentation update (`readme.md` file)

## [1.0.2] - 2020-09-04

### Updated

- Doc update

## [1.0.1] - 2020-08-19

### Changed

- Update app store descriptions
- App store icon is now transparent

### Fixed

- Add billingOptions type and availableCountries

## [1.0.0] - 2020-07-21

### Added

- BillingOptions

### Updated

- APP's icon update
- Document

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
