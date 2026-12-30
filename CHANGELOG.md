# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.6.11] - 2026-12-30

### Added

- **Built-in MCP Server** — HQ API now exposes a Model Context Protocol server at `/mcp`, letting AI assistants search and summarize HQ data through a set of read-only tools
  - Enabled by default; the new `Server:EnableMcp` config option turns it off
  - OAuth discovery via RFC 9728 protected-resource metadata so MCP clients authenticate against the configured Keycloak
  - Tools are hidden from callers without permission, and every tool call is audit logged
  - Tool suite covers staff, client, and project search, charge codes, time entry listing, summarization, and CSV export, invoices and client invoice summaries, PSRs, planning points and plans, project rosters, holidays, and the current user
- **Project Color Status** — New Gray, Green, Yellow, and Red health status on projects and PSRs
  - Set from a status dropdown on the PSR report page by managers, partners, and admins; the color shows on the PSR list, the PSR details header, and the project details PSR list
  - PSR list gains a "Show active only" filter (on by default) that hides reports for inactive projects and gray (default) status
- **PSR Point Summary** — Per-staff allocated and utilized planning points for a PSR week, shown in a new panel on the PSR report page and as Allocated Pts and Utilized Pts columns on the PSR list

### Changed

- PSR report page reorganized into a split layout, adding a markdown preview toggle for the report editor
- Planning points are flagged as over when actual hours exceed the points allocated for the day, shown in blue on the staff dashboard
- Deterministic secondary sorting — project, PSR, and time lists break sort ties by Id for stable ordering
- Keycloak realm redirect URIs widened to accept OAuth callbacks on any localhost port

## [0.6.10] - 2026-12-29

### Changed

- **PSR Time Accept Performance** — Accepting PSR time now uses a single set-based update instead of loading and updating each entry individually
  - Status, date, and charge-code filtering happens in the database query instead of in memory
  - Accepting behavior is unchanged: only Submitted, Resubmitted, and Unsubmitted entries in the PSR period are accepted, and manually set approved hours are preserved

## [0.6.9] - 2026-12-29

### Changed

- **Bulk Add Time to Invoice** — Bulk adding time now assigns invoiced hours on the server and sends only the selected IDs
  - `HoursInvoiced` is set from approved hours, falling back to entered hours, when not already set
  - The per-entry hours update call from the selection page is removed
  - Removing time from an invoice no longer clears `HoursInvoiced`, so re-adding it preserves an edited value

## [0.6.8] - 2026-12-29

### Fixed

- List refresh on load — Charge code, client, holiday, PSR, and staff lists now refresh when the page loads instead of showing stale data

## [0.6.7] - 2026-12-29

### Added

- **Disable Recurring Email Jobs** — New `Server:DisableRecurringEmailJobs` config option (default `false`) stops the recurring staff reminder emails and the weekly staff-hours report, while leaving non-email recurring jobs and user-triggered emails unaffected

## [0.6.6] - 2026-12-29

### Added

- **Project Task Requirement** — Projects now set tasks to Disabled, Optional, or Required, replacing the previous Require Task on/off flag
  - Existing projects default to Optional
  - The task field is disabled when tasks are Disabled and only validated as required when tasks are Required, across the timesheet, admin time forms, and PSR time list
- **Invoice Management Updates** —
  - Invoice create and edit forms now only require a client and invoice number (date defaults to today on create); Total and Total Approved Hours are calculated from the invoice's time entries instead of being entered manually, and creating an invoice redirects to its time page
  - Invoice list shows Invoiced Hours, sorts by date descending by default, and uses deterministic secondary sorts; totals are calculated from associated time entries
  - Invoice Hrs on the add time page is read-only and auto-populates from the invoiced, approved, or entered hours shown in the Invoice Hrs column, with sorting by invoice hours and newly created entries appearing at the top
- **Admin Time Upsert Endpoint** — Separate administrator-only endpoint for creating and editing time entries with an explicit status
- **Framework-Aware NuGet Update Script** — `src/dotnet/update-packages.cs` replaces `update-packages.sh` and updates packages to the newest version that supports the project's target framework instead of blindly moving to the latest version

### Changed

- Package and GitHub Actions updates
- CsvHelper 34 migration — CSV imports, exports, and the time export were migrated to CsvHelper 34's record-map API, preserving existing import and export behavior
- **New HQ Logo** — New logo used in the site header, favicon, email templates, and Keycloak login/account themes; README expanded with the logo, CI/CD badges, and project overview
- PSR tab on the project details page renamed to "PSR Time"; loading and "No records found" states added to the PSR week and PSR time tables, and a "No matching records found" row is shown when search or filter results return zero
- Table and header polish — Dates no longer wrap in table lists, active navigation links are bold, and the sign out button is full width in the header

### Fixed

- **Bulk Removal of Time from Invoices** — Removing multiple time entries from an invoice now works reliably and reports an error if any selected entry is missing or was not invoiced
- **Time Status Clobbered on Edit** — Staff time create and edit no longer overwrite the entry's status; only the admin time endpoint changes status
- **Missing Required Task or Activity on Submit** — Submitting time entries missing a required task or activity now fails with a clear error instead of silently skipping those entries
- Invoice add time — Selected hours now use the invoiced/approved/hours value shown in the Invoice Hrs column, and the required red highlight is cleared after a new time entry is successfully submitted
- "Invoice already exists" error now clears after the invoice is updated successfully
- Validation error message no longer remains on the input fields after an activity is successfully created

## [0.6.5] - 2026-09-17

### Fixed

- **Closed Charge Code Handling** — Charge codes for closed projects (inactive) are now handled gracefully
  - Timesheet, planning points, and PSR time entries display the charge code even when it is no longer in the active charge code list
  - Time entries cannot be submitted and plans cannot be saved when the assigned charge code is inactive, with a clear error
  - Editing a PSR time entry no longer clears the charge code when it cannot be resolved from the active list
  - Plan save failures show an error toast and keep the dialog open until the save succeeds

### Added

- **Invoice Time Management** —
  - Bulk delete of time entries from an invoice (select all and per-row checkboxes with a Remove Time button)
  - Sorting by project, activity, and task on the invoice add time page
  - Toast notifications on invoice create/edit; save button disabled until the form is modified
  - Invoiced hours updates reflected in the invoice total without a full page refresh
- **Project Details Search** — PSR week of date picker and PSR time search on the project details page
- "No records found" text on project activity and roster tables

### Changed

- Case insensitive sorting — String sorts on list APIs now use a case insensitive `ToLower` approach instead of `EF.Property`
- PM Report and PSR tabs on the project details page are disabled until a weekly PSR record is selected

### Fixed

- Pagination breaking when changing filters on the PSR list and time list while on a page beyond the new result count (filters now reset to the first page)
- 25 per page table option now correctly selects 25 items
- Add activity and add staff member forms on the project view page — partner role can now submit
- Form validation on the staff dropdown of the new time record row on invoice details

## [0.6.4] - 2026-09-17

### Added

- **SMTP2GO Email Service** — New email provider that sends via the SMTP2GO API using an API key

## [0.6.3] - 2026-08-11

### Changed

- **Angular 22 upgrade** — Upgraded Angular framework and all related packages from v17 to v22
  - Migrated to new Angular control flow syntax (`@if`, `@for`) replacing `*ngIf`, `*ngFor`
  - Switched build system from `@angular-devkit/build-angular` to `@angular/build`
  - Updated TypeScript from v5 to v6 with `bundler` module resolution
  - Adopted `provideAppInitializer` and `provideZoneChangeDetection` for app configuration
  - Set `ChangeDetectionStrategy.Eager` on components and removed explicit `standalone: true`
- **ESLint flat config migration** — Replaced `.eslintrc.json` with `eslint.config.js` flat config format, upgraded ESLint from v8 to v10, and migrated to `rxjs-x`/`rxjs-angular-x` plugins
- **Node.js 24** — CI/CD workflows updated to use Node.js 24

### Fixed

- Project number generation — Handle nullable max when no other projects exist
- Quote number generation — Handle nullable max when no other quotes exist

## [0.6.2] - 2026-08-06

### Fixed

- Build — Removed BaseController inheritance from ServicesAgreementServiceV1

## [0.6.1] - 2026-08-06

### Added

- Time entry status management — Set and edit status on time entries
- Admin unsubmit button on staff timesheet to unsubmit all submitted time records
- Time entry cut-off date assignment in staff admin area
- Windows timezone support for Eastern Time
- DEVELOP.md with development setup documentation
- Seed method to generate test projects, charge codes, and test users in development

### Changed

- Package updates
- Upgraded to .NET 10
- Docker Compose improvements and cleanup

### Fixed

- Invoice list page filter styling
- Activity and task form field validation when switching charge codes
- Narrow gap between billable and required tasks fields on project pages

## [0.6.0] - 2025-09-04

### Added

- Invoicing functionality — Create, view, and manage invoices with time entries
  - Invoice creation with client selection and invoice number
  - Invoice details page with time entry management (add, edit, delete time)
  - Invoice list with search and filtering
  - Add time entries to existing invoices
- Upcoming filter to Holiday list
- Project manager filter to points page
- Ability to require activities and/or tasks on projects

### Changed

- Package updates
- Upgraded Duende.AccessTokenManagement
- Staff hour email priority changed from high to normal
- Reject time entry email template updated to show separate Activity and Task fields based on project configuration

### Fixed

- PSR unsubmitted styling
- Staff selection in PSR list
- Autocomplete closing on clicking items
- Employee hours email template styling
- Markdown styling for list elements

## [0.5.9] - 2025-06-23

### Changed

- Upgraded Duende.AccessTokenManagement

## [0.5.8] - 2025-06-17

### Changed

- Package updates

## [0.5.7] - 2025-06-17

### Fixed

- Employee hours email template styling

## [0.5.6] - 2025-02-13

### Fixed

- Time entry validation

## [0.5.5] - 2025-02-12

### Changed

- Staff list feedback

### Fixed

-  PSR unsubmitted styling

## [0.5.4] - 2025-02-10

### Removed

- Default ShowCurrentOnly filter on GetProject request

## [0.5.3] - 2025-02-10

### Added

- Secondary sort to timesheet day view so new time entries appear at the top by default matching v0.4 functionality

## [0.5.2] - 2025-02-10

### Removed

- Default ShowCurrentOnly filter on GetStaff request

### Fixed

- Vacation planning point logic to account for 4 hour increments
- Month view not looking at time entry cutoff when looking at time in the past (hide new time entry row if the time entry cutoff is after the end of the month)
- Heading on staff admin edit page
- Rejected time filtering on timesheet
- Resubmitting rejected times
- Billable filter not filtering in time export

### Changed

- Weekly staff hour email formatting
- Renamed At Customer status to At The Client
- Default S charge codes max to 24 hours
- Only generate holiday time entries when creating a holiday if the holiday is within the current week period

### Added

- "Today" button to timesheet that jumps you back to today
- Sorting support to day view

## [0.5.1] - 2025-01-13

### Fixed

- Linter errors

## [0.5.0] - 2025-01-13

### Added

- Max hour time limit to projects
  - Configurable on project edit page
- Logging and metrics support with OpenTelemetry
- Points reminder email
  - Sends Monday at 12PM EST
- Plan reminder email
  - Sends daily at 10AM EST
- Link to project on PSR list and PSR detail page
- Automatically add vacation planning points based on time entries
  - Generates Friday at 8AM EST for the following week
- Filtering staff by jurisdiction on staff list
- Staff name to points modal on points page
- Show current only filter to project list
- Send staff notification if a PM or admin modifies their points
- Send weekly staff hour summary email Monday at 12:15PM EST
- Database indexes to improve performance
- Updated holiday time entry to be re-entrant and called when a new holiday is added after they are generated
- Timesheet month view

### Fixed

- User list not filtering
- File download bug (Quotes, Exports, etc.)
- Fixed PSR list autocomplete z-index bug
- Client name sorting on project list
- PSR header not updating after changing/ editing time
- PM Can't adjust charge code or activity/task on resubmitted time on PSR time table 
- Hide edit icon on points page if user does not have permission
- Updated logic for calculating PSRs to generate for closed projects with time for the previous week

### Changed

- Sort project managers by name in project crud dropdown
- Added staff management under admin dropdown
- Allow PMs to edit project rosters
- Charge code list refactor
- Holiday list refactor
- Staff list refactor
- Time list refactor
- PSR list refactor
- Allow admin to change client on project
- Gray PSR row on PSR list if current period
- Update status options with list from MJT
  - In The Office
  - At Customer
  - WFH
  - WFH AM
  - WFH PM
  - Vacation
  - Sick
  - Holiday
- Time admin updates
  - Add billable filter to list
  - Approved by in list can be removed
  - Change filters to autocomplete, update format of projects to use expanded charge code (QXXX: Client: Project)
  - Add the ability to create time entries
  - Add the ability to change date on edit page
  - Add the ability to delete a time entry for admins only
- Optimized dashboard response time by removing unused fields

## [0.4.16] - 2024-11-04

### Fixed

- Staff create routing

## [0.4.15] - 2024-08-19

### Added

- Ability to edit planning points from points UI
- Additional statuses
  - Working from home morning
  - Working from home afternoon

### Fixed

- Email logo issue
- Client name on project detail

### Changed

- Show toast notification after submitting PSR instead of second confirm
- Show all chage codes on PSR time entries
- Planning points display
  - Charge code prefix: Client Name: Project Name

## [0.4.14] - 2024-08-19

### Fixed

- PSR auto submit not working

## [0.4.13] - 2024-08-12

### Fixed

- Planning points usability updates

## [0.4.12] - 2024-08-11

### Fixed

- Link to staff details on planning points UI

## [0.4.11] - 2024-08-11

### Fixed

- Planning point sorting due to regression from auto-sorting holiday/vacation/sick time at the end

## [0.4.10] - 2024-08-11

### Changed

- Renamed `Timesheets` back to `Staff`
- Renamed `Timesheet` on `Staff` list to `View`
- Added `Time` back to main nav
- Removed admin ability to manage other staff members time
- Allow PMs to modify points for other staff members

## [0.4.9] - 2024-08-09

### Fixed

- Restrict project edit, roster management, and activity management to admin users
- Reload HQ if authentication callback fails

### Change

- Header cleanup
  - Responsive for tablet screen size
  - Added dropdown menu

## [0.4.8] - 2024-08-08

### Fixed

- Time export

## [0.4.7] - 2024-08-08

### Changed

- Sick, Holiday and Vacation planning points are sorted at the end of points when saving to server
- Split PSR auto submit for 0 booking hour projects into a separate process to run for the previous week Monday at noon
- Mark quotes and projects associated with inactive charge code as "Completed"
- Ignore unsubmitted time for current week PSRs when calculating metrics

### Fixed

- Adjusted `tabindex` on date input on timesheet to prevent Chrome from tabbing through date components when tabbing from hours input
- Only show charge code change prompt on PSR if charge code actually changes
- Setting and getting status date timezone handling
- Prevent autocomplete from going off screen

## [0.4.6] - 2024-08-08

### Fixed

- Missing delete and clear icons in timesheet
- Timezone handling when getting todays date when getting/updating status
- PSR list no longer highlights current week PSRs red
- PSR submit button is disabled for current week PSRs

### Changed

- Hide drodpown arrow on select list if readonly
- Autocomplete border color from white to black
- Order projects staff is a member of at the top of the charge code list, non-member projects are grey but still selectable
- Condensed planning point summary page to fit more info, truncate long project names, switched to single line

## [0.4.5] - 2024-08-08

### Added

- Planning points summary page

## [0.4.4] - 2024-08-07

### Changed

- Updated time export to split activity and task
  - If activities are added to projects after the fact, the previously entered tasks are still in the database but inaccessible in the UI, this allows it to be available for export

### Fixed

- When unsubmitted a time entry from PSR, set status to back to Submitted
- Filter points to active charge codes only
- Conditionally make activity required on timesheet for projects that have them defined
- Prevent submitting time without activities when it is required

### Added

- Activity management to projects
- Roster management to projects
- Timesheets section
  - A readonly view of any staff's timesheet, plan markdown and points is available from timesheets page
- Automatically create points based on defined holidays
  - 2 points are added working up from the bottom, if a point is already assigned it does not overwrite it

## [0.4.3] - 2024-08-05

### Changed

- Exclude unsubmitted time from PSR time list
- Added label to date input component
- Added ability to specify which values are returned from `enumToArray`
- Project create/edit updates
  - Simplified and added missing fields to project create/edit forms

## [0.3.27] - 2024-08-05

### Changed

- Bump MimeKit version

## [0.3.26] - 2024-08-05

### Changed

- Allow 0 hours when changing PSR time

## [0.4.2] - 2024-08-02

### Fixed

- Timesheet page height/scrolling

### Changed

- Insert previous icon on plan and PSR reports
- Default markdown preview to collapsed on PSR detail
- Integrated autocomplete on PSR time list
- Set width on charge code column in point UI
- Filter charge codes on PSR time to only active

## [0.4.1] - 2024-08-02

### Changed

- Updated default log level for Microsoft.AspnetCore source to Information
- Voltron chargecode import sets project type based on charge code prefix
- Creating a project now always creates a charge code
  - The charge code type is based on the project type (General, Ongoing, Quote, Service)
- "No matching records found" table element now uses darker background
- Hide Invoices and Services from client details and main navigation until fully implemented

### Added

- ProjectType enumeration
- CSV helper classmap to time export
  - Reordered columns to more closely match legacy timesheet format
- QuoteNumber can now be entered on quote create/edit forms
  - If it exists already, it will error
  - If it does not exist, it will be set
  - If not defined, the quote number will be calculated as the next quote number based on the max quote number in the database
- Reusable table component
  - While waiting for response from API, the table will pulse to indicate it is loading
  - Reusable footer, styling, loading indicator and sort handling
- CoreModule that automatically imports/exports all the reusable components (inputs, tables, etc.)
- File upload input component
- PDF upload to quote create/edit
- PDF download to quote list
- `formControlChange` helper function for better reactive form handling
- `enumToArray` helper function to generate list of enum values for populating dropdowns

## [0.4.0] - 2024-08-02

### Changed

- Quote feedback
  - New quote should default status to draft
  - New quote should default date to today
  - New quote form restricts value to number type
  - Made Quote columns sortable
  - Edit functionality
  - Allow entering quote number (auto generates if blank)
- Project feedback
  - Disable quote selection until a client is selected
  - Automatically set project name to quote name after selection
  - Set rate to clients default rate
  - Preserve selected PSR when switching tabs on project details
- Client list uses new UI components
- Client create/edit uses new UI components
- Use accepted hours when calculating progress on projects and PSR lists
  - If not accepted yet, uses entered hours
- Allow PM to enter 0 hours on PSR time list
- Updated PSR view to use a split view showing both report and time on the same screen
- PSRs are now generated for the current week
  - PSRs for the current week can not be submitted until the following week
- PSR list updates
  - Removed Hrs Total and Hrs Available
  - Renamed Hrs This to Hrs
  - Added period filter (Default to LastWeek)

### Added

- Consitent validation on forms when creating/editing entities
- Toast notification when PSR report is updated
- HQ Table styling to rendered Markdown
- Staff name to rejected time entry email notification
- Link styling to Markdown styles
- Status filter to time list
- Rejection notes icon on resubmitted time entries
- Reject button to resubmitted times in PSR time list
- Reusable UI components
  - Button
  - Search input
  - Progress bar
  - Date input
  - Text/date/number input
  - Panel
  - Form label
  - Tabs
  - Select
  - Textarea
- Word wrapping on PSR PM report editor
- Automatically generate holiday time entries based on defined holidays
- "Show Current Only" filter to staff list, default to checked
- Horizontal panel UI component
- Plan markdown editor with preview to timesheet
- Reminder email to staff with any rejected time entries that need resubmitted
- Autocomplete UI component
- Planning points UI to timesheet

### Fixed

- Missing `ProjectManagerId` on get PSR response
- Reminder emails filter to only active staff
- Bug when clearing data on PSR list
- Table column widths for consistent size when paginating

## [0.3.25] - 2024-07-09

### Fixed

- Missing `ProjectManagerId` on get PSR response

## [0.3.24] - 2024-07-08

### Fixed

- PSR time accept status handling

## [0.3.23] - 2024-07-07

### Fixed

- Staff role PSR view table layout bug

### Added

- Email notifications
  - Added Rejected email notification when PSR time entry is rejected
  - Added Resubmitted email notification when time entry is resubmitted
  - Added time entry reminder email notification that sends an email to any staff who have 0 entries in HQ Friday @ 8AM
  - Added time submission reminder email notification that sends an email to any staff who have 0 entries or any unsubmitted entries in HQ Monday @ 8AM

## [0.3.21] - 2024-07-05

### Added

- `ForwardedHeadersOptions` section to configuration so forward headers from Nginx are handled properly
- `AllowedOrigins` section to configuration to configure CORS

## [0.3.20] - 2024-07-04

### Fixed

- Sort staff dropdown by name on time list
- Voltron charge code import not setting project status
- Filter used vacation hours to current year

### Added

- Hangfire with weekly time processing recurring jobs
- Duplicate time entry button
- Ability to change dates on time entries
- Holiday admin
- Email template and email services
- `This Year` to period dropdown on time list

### Changed

- When importing voltron time as `Accepted` status, automatically set approved hours

## [0.3.19] - 2024-07-03

### Fixed

- Hours input on timesheet missing `min` attribute allowing negative values
- Admin time edit authorization check
- Staff access to time list
- Green color on timesheet

### Added

- "Insert Previous Report" to PSR report tab
  - If a previous PSR exists, clicking this button will insert the last PSR markdown at the current cursor position
- "Create User" checkbox when adding staff to automatically create user
- Accessibility improvements to dashboard (added hover text)
- Hour total statistics to time list

## [0.3.18] - 2024-07-02

### Changed

- Refactored time entry component to use explicit blur events to trigger event emitter to prevent duplicate requests and conflicts with observable streams based on valueChanges
- Made toast styling a little more apparent
- After creating a new time entry, the new time row hours is automatically focused

### Added

- `To PSR date` to `hrs total` summary underneath progress bar on PSR list page to indicate the total is for the PSR week, not now
- `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` for data protection key persistence to Entity Framework context
- `min` validator to hours on time entry
- Display rejection notes in modal when clicking the icon

### Fixed

- Red validation borders on time entry are now displayed when form is touched
- Ignore `HostAbortedException` exception when host is stopping
- Bug when resetting time the date is cleared
- Extra whitespace in confirm modal when rejecting a time entry from PSR time list

## [0.3.17] - 2024-07-01

### Fixed

- Vacation calculations

## [0.3.16] - 2024-07-01

### Change

- Sort projects by name on timesheet entry

## [0.3.15] - 2024-06-30

### Added

- Additional debug output to voltron time import

## [0.3.14] - 2024-06-30

### Fixed

- Charge code create form validation
- Timesheet dashboard color consistency
- Angular linter warnings and errors
- Vacation hour calculations

### Added

- Skipped counts to voltron timesheet import response
- Rejected time UI (red button if there is any rejected time for correction)
- Storage service implementation
  - Database
  - Filesystem
- RXJS linting rules
- RXJS angular linting rules
- Arguments to voltron import to support specifying status
- CapturedAt timestamp to time entries
- Endpoint to capture unsubmitted time based on time range
- Endpoint to bulk set time entry cutoff dates on staff
- Weekly time processing subcommand
  - Captures unsubmitted time for previous PSR week
  - Generates PSRs for previous PSR week
  - Update time entry cutoff date on all staff to start of current PSR week

### Changed

- Restrict time creation, modification and delete based on cutoff date
- PSR list will now highlight a row red if the report is unsubmitted or if there are any time entries within the PSR period that are not Accepted or Rejected

## [0.3.13] - 2024-06-28

### Fixed

- Handling charge code creation when creating a quote
- localstorage token renewal when multiple tabs are open

## [0.3.12] - 2024-06-27

### Fixed

- Time entry feedback
  - Red outline on invalid inputs
  - Red chit on invalid time entries
  - Added pill charge code if no project is selected yet
  - Gray text on readonly time entry states
  - Filter to active charge codes only
  - Added reset button (X)
  - Black border on inputs
  - Disable submit button if no pending time
- Consistent error handling on forms
  - Use `markAllAsTouched()` when attempting to submit a form to trigger validation display on invalid fields
  - Consistent handling of 400 response from server
- Disabled unimplemented buttons
- Fixed broken links
- Fixed PSR list selected PSR state on project view
- Fixed PSR tabs on project view
- Fixed project status filter

## [0.3.11] - 2024-06-26

### Changed

- Renamed My Dashboard to Home and moved to front of nav menu

## [0.3.10] - 2024-06-26

### Fixed

- Dashboard date filter bug when clearing date
- Handled rejection/approval back and forth with PSR
- Extra time entry update requests

## [0.3.9] - 2024-06-26

### Fixed

- Missing `AutoLoginPartialRoutesGuard` guard and page title on dashboard route

## [0.3.8] - 2024-06-26

### Added

- Time entry dashboard

## [0.3.7] - 2024-06-25

### Added

- Unit tests for AddPeriod extension method

### Fixed

- Project search filtering and progress bar

## [0.3.6] - 2024-06-21

### Fixed

- Client project status filtering
- Admin time UI
  - Filter
  - Export

## [0.3.5] - 2024-06-20

### Fixed

- CLI null reference exception if notes are empty
- Newlines in CLI output messages
- Client feedback

### Added

- StaffId to CLI state object for querying time
- Labels to all form inputs, search fields
- `AcceptedBy` staff to time entries to track who accepted the time entry
- Authorization checks to Angular project
  - Staff can view mostly everything and executive/admin users can create/edit everything
- No records found on client table lists

- Code formatting CI checks
  - Angular linter
  - .NET format

### Fixed

- Warnings and lint errors

## [0.3.4] - 2024-06-17

### Fixed

- CSV text wrapping in CLI output helper
- CLI API error handling consistency

### Added

- `DateOnlyExtensions` extension methods for calculating time periods based on a given input date
  - Year
  - Quarter
  - Month
  - Week
- Activities/task handling on PSR time list
  - Projects with activities assigned show a dropdown of available activities
  - Projects without activities show a freeform text field
- Time entry API
  - Create/edit
  - List
  - Delete
- CLI time entry
  - Create/edit
  - List
  - Delete

## [0.3.3] - 2024-06-11

### Added

- Toast service
  - Toast notifications to PSR time list after API calls

### Fixed

- Client edit button alignment

### Changed

- PSR week generation to Saturday to Friday

## [0.3.2] - 2024-06-11

### Changed

- PSR updates
  - Added summary total hours, fields for sorting based on project status
  - Cleaned up columns on PSR list
  - Progress bar and % calculation is now dynamic based on project status
  - Swapped red color from progress bar and PSRs that need submitted
  - Highlight unsubmitted PSRs red
  - Only generate PSRs for projects that are Ongoing or InProduction

## [0.3.1] - 2024-06-10

### Added

- Modal service with custom alert, confirm and prompt modals

### Removed

- Filter to only show latest or late PSRs on PSR list

### Changed

- Unified Quote and Project status enums
- PSR details feedback
  - Removed 'Deselect All' button
  - If not time is available to be 'Accepted' the 'Accept' & 'Accept All' buttons should be in a disabled state with a grayed out theme
  - Date is unwrapped
  - Rejected time entry can be edited by changing it back to pending
  - PM Report - if report has been submitted, 'Submit' button is in a disabled state until an edit is made

## [0.3.0] - 2024-06-09

### Fixed

- Page titles on staff routes
- Client modal pagination size too large

### Changed

- Preserve filters, page size and current page when navigating away from PSR list into PSR time and report view

### Added

- "No matching records found" when no results are returned from API
- Saving indicator to PSR report when saving markdown to API
- WIP project management
- WIP charge code management

## [0.2.1] - 2024-06-05

### Added

- `DB_SSL_MODE` parameter to API database configuration
- User import API endpoint
- Angular role auth guards

## [0.2.0] - 2024-06-03

### Added

- Markdown preview to PM report editor

## [0.1.1] - 2024-06-02

### Removed

- Snackbar prototype display when modifying charge code, activity/task and description on PSR time review page.

## [0.1.0] - 2024-06-02

### Added

- Initial release.

[unreleased]: https://github.com/sancsoft/hq/compare/v0.6.11...HEAD
[0.6.11]: https://github.com/sancsoft/hq/compare/v0.6.10...v0.6.11
[0.6.10]: https://github.com/sancsoft/hq/compare/v0.6.9...v0.6.10
[0.6.9]: https://github.com/sancsoft/hq/compare/v0.6.8...v0.6.9
[0.6.8]: https://github.com/sancsoft/hq/compare/v0.6.7...v0.6.8
[0.6.7]: https://github.com/sancsoft/hq/compare/v0.6.6...v0.6.7
[0.6.6]: https://github.com/sancsoft/hq/compare/v0.6.5...v0.6.6
[0.6.5]: https://github.com/sancsoft/hq/compare/v0.6.4...v0.6.5
[0.6.4]: https://github.com/sancsoft/hq/compare/v0.6.3...v0.6.4
[0.6.3]: https://github.com/sancsoft/hq/compare/v0.6.2...v0.6.3
[0.6.2]: https://github.com/sancsoft/hq/compare/v0.6.1...v0.6.2
[0.6.1]: https://github.com/sancsoft/hq/compare/v0.6.0...v0.6.1
[0.6.0]: https://github.com/sancsoft/hq/compare/v0.5.9...v0.6.0
[0.5.9]: https://github.com/sancsoft/hq/compare/v0.5.8...v0.5.9
[0.5.8]: https://github.com/sancsoft/hq/compare/v0.5.7...v0.5.8
[0.5.7]: https://github.com/sancsoft/hq/compare/v0.5.6...v0.5.7
[0.5.6]: https://github.com/sancsoft/hq/compare/v0.5.5...v0.5.6
[0.5.5]: https://github.com/sancsoft/hq/compare/v0.5.4...v0.5.5
[0.5.4]: https://github.com/sancsoft/hq/compare/v0.5.3...v0.5.4
[0.5.3]: https://github.com/sancsoft/hq/compare/v0.5.2...v0.5.3
[0.5.2]: https://github.com/sancsoft/hq/compare/v0.5.1...v0.5.2
[0.5.1]: https://github.com/sancsoft/hq/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/sancsoft/hq/releases/tag/v0.5.0
[0.4.16]: https://github.com/sancsoft/hq/compare/v0.4.10...v0.4.16
[0.4.15]: https://github.com/sancsoft/hq/compare/v0.4.10...v0.4.15
[0.4.14]: https://github.com/sancsoft/hq/compare/v0.4.10...v0.4.14
[0.4.13]: https://github.com/sancsoft/hq/compare/v0.4.10...v0.4.13
[0.4.12]: https://github.com/sancsoft/hq/compare/v0.4.10...v0.4.12
[0.4.11]: https://github.com/sancsoft/hq/compare/v0.4.10...v0.4.11
[0.4.10]: https://github.com/sancsoft/hq/compare/v0.4.9...v0.4.10
[0.4.9]: https://github.com/sancsoft/hq/compare/v0.4.8...v0.4.9
[0.4.8]: https://github.com/sancsoft/hq/compare/v0.4.7...v0.4.8
[0.4.7]: https://github.com/sancsoft/hq/compare/v0.4.6...v0.4.7
[0.4.6]: https://github.com/sancsoft/hq/compare/v0.4.5...v0.4.6
[0.4.5]: https://github.com/sancsoft/hq/compare/v0.4.4...v0.4.5
[0.4.4]: https://github.com/sancsoft/hq/compare/v0.4.3...v0.4.4
[0.4.3]: https://github.com/sancsoft/hq/compare/v0.4.2...v0.4.3
[0.4.2]: https://github.com/sancsoft/hq/compare/v0.4.1...v0.4.2
[0.4.1]: https://github.com/sancsoft/hq/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/sancsoft/hq/releases/tag/v0.4.0
[0.3.27]: https://github.com/sancsoft/hq/compare/v0.3.26...v0.3.27
[0.3.26]: https://github.com/sancsoft/hq/compare/v0.3.25...v0.3.26
[0.3.25]: https://github.com/sancsoft/hq/compare/v0.3.24...v0.3.25
[0.3.24]: https://github.com/sancsoft/hq/compare/v0.3.23...v0.3.24
[0.3.23]: https://github.com/sancsoft/hq/compare/v0.3.21...v0.3.23
[0.3.21]: https://github.com/sancsoft/hq/compare/v0.3.20...v0.3.21
[0.3.20]: https://github.com/sancsoft/hq/compare/v0.3.19...v0.3.20
[0.3.19]: https://github.com/sancsoft/hq/compare/v0.3.18...v0.3.19
[0.3.18]: https://github.com/sancsoft/hq/compare/v0.3.17...v0.3.18
[0.3.17]: https://github.com/sancsoft/hq/compare/v0.3.16...v0.3.17
[0.3.16]: https://github.com/sancsoft/hq/compare/v0.3.15...v0.3.16
[0.3.15]: https://github.com/sancsoft/hq/compare/v0.3.14...v0.3.15
[0.3.14]: https://github.com/sancsoft/hq/compare/v0.3.13...v0.3.14
[0.3.13]: https://github.com/sancsoft/hq/compare/v0.3.12...v0.3.13
[0.3.12]: https://github.com/sancsoft/hq/compare/v0.3.11...v0.3.12
[0.3.11]: https://github.com/sancsoft/hq/compare/v0.3.10...v0.3.11
[0.3.10]: https://github.com/sancsoft/hq/compare/v0.3.9...v0.3.10
[0.3.9]: https://github.com/sancsoft/hq/compare/v0.3.8...v0.3.9
[0.3.8]: https://github.com/sancsoft/hq/compare/v0.3.7...v0.3.8
[0.3.7]: https://github.com/sancsoft/hq/compare/v0.3.6...v0.3.7
[0.3.6]: https://github.com/sancsoft/hq/compare/v0.3.5...v0.3.6
[0.3.5]: https://github.com/sancsoft/hq/compare/v0.3.4...v0.3.5
[0.3.4]: https://github.com/sancsoft/hq/compare/v0.3.3...v0.3.4
[0.3.3]: https://github.com/sancsoft/hq/compare/v0.3.2...v0.3.3
[0.3.2]: https://github.com/sancsoft/hq/compare/v0.3.1...v0.3.2
[0.3.1]: https://github.com/sancsoft/hq/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/sancsoft/hq/releases/tag/v0.3.0
[0.2.1]: https://github.com/sancsoft/hq/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/sancsoft/hq/releases/tag/v0.2.0
[0.1.1]: https://github.com/sancsoft/hq/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/sancsoft/hq/releases/tag/v0.1.0
