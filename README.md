# Research Outline Builder
A tool for researchers to plan papers before writing, build a reorder-able outline and attach sources to each section as you find them.

**Deploying the hosted app?** See [DEPLOYMENT.md](docs/DEPLOYMENT.md), or run `scripts/release.sh` (see [Release with the script](docs/DEPLOYMENT.md#release-with-the-script)).

## The Problem

Researchers collect sources way before they start writing, and it's easy to lose track of which source goes where, especially since the structure of the paper is usually still changing at that point. Sources live in one tool, the outline lives in your head or a doc somewhere, and the draft lives somewhere else entirely, with nothing tying them together.

## Core Functionality

- Build an outline made up of sections (Introduction, Literature Review, Methodology, Results, Discussion, Conclusion, or custom ones)
- Reorder sections at any time as the structure of the paper changes
- Keep sources in a shared Resource Library and attach them to sections as you find them. The same resource can be used in many sections and outlines. A resource can be:
  - A journal article
  - A news article
  - Media (image, video, dataset, etc.)
  - A custom placeholder for something you haven't sourced yet (e.g. "need a bar chart comparing X and Y")
- Archive resources you no longer need instead of deleting them. Archived resources stay in outlines that already use them and can be restored at any time.
- See every change made to a resource in its change log, including which outlines and sections were affected

## Data Model

The main pieces:

- **Outline** – the paper itself
- **Section** – ordered pieces of the outline, each with the resources attached to it
- **Account** – a person who uses the app; each outline and each resource belongs to one account
- **Resource** – a source in the Resource Library, with a type field (journal article, news article, media, or placeholder), since each type needs different info attached (author/year/DOI for a journal article vs. a short note for a placeholder). A resource can be attached to many sections.

Resources also keep a change log. The full tables and rules are in [Pages & Data](#pages--data) below.

## Interface

The main screen is the outline view: a reorderable list of sections you can open and edit, with resources for each section listed underneath. Adding a resource to a section lets you pick one from the Resource Library or create a new one. Creating a resource opens a form where you pick the type first, then fill in the fields that make sense for that type. Every page is described in [Pages & Data](#pages--data) below.

## Planned Integrations (stretch goals)

- **Mendeley** – pull sources directly from an existing reference library instead of typing them in manually
- **Word export** – export the outline into a Word doc as a starting draft, with sections and resource notes already laid out

## Similar Tools

Zotero and Mendeley manage sources but aren't built around an outline. Scrivener has an outline view but doesn't track sources by section or connect to a reference manager. This project sits in the middle: outline first, sources attached at the section level, eventually linked to the tools people already use.

## Pages & Data

This section plans out what pages the app has, what the user enters and sees on each one, and what gets stored. Everyone has their own account and sees only their own outlines and resources (see Register and Log in below). Accounts came in v1.1; the first version had no login.

Each account has its own outlines and its own **Resource Library**, separate from any one outline. The same resource can be attached to many sections, across any number of your outlines. Resources are never deleted (except when you delete your whole account). Instead they can be archived, which keeps them in every outline that already uses them but takes them off the list of resources you can add to a section. An archived resource can be restored at any time. Resources can be edited, and edits show up everywhere the resource is used. Every change is recorded in the resource's change log.

### Pages

Every page needs you to be signed in, except Register, Log in, Privacy, and the error page. If you're signed out, any other page sends you to Log in, then back to the page you asked for. The navbar only shows My Outlines and Resource Library when you're signed in.

**Every page shows and changes only your own data.** Lists, counts, and searches only include your outlines and resources, and opening or changing someone else's outline, section, resource, or link (for example by typing its number into the address) shows Not Found, exactly as if it didn't exist.

**1. My Outlines (home page)**
- **Shows:** a list of your outlines with the title, description, number of sections, and when each one was last updated
- **User can:** open an outline, create a new one, edit or delete an existing one, go to the Resource Library

**2. Create / Edit Outline**
- **Inputs:** Title (required), Description (optional)
- **After saving:** goes to the Outline View for that outline

**3. Outline View (main screen)**
- **Shows:** the outline's sections in order, with the resources attached to each section listed underneath it
- **User can:**
  - move a section up or down with arrow buttons
  - add, edit, or delete a section
  - add a resource to a section
  - edit a resource's notes for that section
  - remove a resource from a section (this only removes it from that section; the resource stays in the Resource Library)
- Each resource shows its type, its title, a short summary (authors and year for a journal article, for example), and any notes for that section
- Archived resources still show up in sections they were added to before they were archived, with an "Archived" label

**4. Add / Edit Section**
- **Inputs:**
  - Section name, picked from a dropdown (Introduction, Literature Review, Methodology, Results, Discussion, Conclusion) or typed in as a custom name
  - Notes (optional)
- New sections are added at the bottom of the outline and can be moved from there

**5. Add Resource to Section**
- **Shows:** the active (not archived) resources in your library, which can be filtered by type or searched by title. Resources already in this section aren't listed. Only your own resources can be added to your sections.
- **Inputs:**
  - the resource to add
  - Notes for this section (optional), for how you plan to use the resource in this part of the paper
- **User can also:** create a new resource (goes to pages 8 and 9, then comes back here with the new resource selected)
- **After saving:** goes back to the Outline View with the resource listed under its section
- A resource that's already in the section (for example, from a double-click on Add, or a second tab) shows "… is already in [section]" and isn't added again, even when two adds arrive at the same moment

**6. Resource Library**
- **Shows:** every resource in your library with its type, title, the start of its description, and how many of your sections use it. A filter switches between active and archived resources, and the counts on it are only your own.
- **User can:** create a resource, and on each row (under **Actions**): **View** it (opens Resource Details), **Edit** it, whether it's active or archived (after saving or canceling, comes back to the list as it was: same tab, filter, and search), **Archive** an active one, or **Restore** an archived one. There is no delete option.
- Restoring happens right away with a Restore button (no confirmation page), since it doesn't remove anything

**7. Resource Details** (`/resources/{id}`)
- **Shows:**
  - the resource's type, title, description, and the fields for its type (blank ones show "None"), when it was created, and whether it's archived (with the date it was archived)
  - the sections that use it, grouped by outline, with links to each outline and to each section in it
  - the change log: a list of every change, newest first. Each entry shows:
    - the date and what happened (created, edited, archived, restored)
    - for edits, each changed field's old and new value, by the same label its form uses (for example "Journal Name", or "Author(s)" on a news article); dates show the same way as on the page, and a blank value shows "(blank)"
    - the sections affected by the change, grouped by outline. Outlines and sections that still exist link to the Outline View; deleted ones show their old name with "(deleted)"
- **User can:** edit the resource (and come back here after saving or canceling), archive it (through the Archive Resource Confirmation), or restore it (right away, and stay on this page)
- Only your own resource: someone else's, or one that doesn't exist, is Not Found

**8. Create Resource: Step 1, Choose Type**
- **Inputs:** resource type (Journal Article, News Article, Media, or Placeholder)
- Leads to the form for that type

**9. Create / Edit Resource: Step 2, Enter Fields**
- **Inputs:** Title, Description, and the fields for the chosen type (see the Resource fields below)
- Editing a resource updates it everywhere it's used, and each changed field is added to the change log
- The resource type can't be changed after the resource is created
- **After saving:** goes back to wherever the user came from (the Resource Library, Resource Details, or Add Resource to Section)

**10. Archive Resource Confirmation**
- Explains that the resource will stay in every section it's already in, but can't be added to any new sections until it's restored
- **After archiving:** goes back to the Resource Library

**11. Delete Confirmation** (outline or section)
- Asks "Are you sure?" before deleting. Deleting a section removes its links to resources, and deleting an outline removes its sections and their links. The resources themselves are never deleted and stay in the Resource Library.

**12. Register** (`/identity/account/register`)
- **Inputs:** Email (required, one account per email), Password and Confirm password (at least 8 characters, with an uppercase letter, a lowercase letter, and a number)
- **After registering:** you're signed in and go to My Outlines
- Linked from **Register** in the navbar when you're signed out

**13. Log in** (`/identity/account/login`)
- **Inputs:** Email, Password, Remember me
- **After logging in:** goes back to the page that sent you to Log in, or My Outlines
- **Log out** is in the navbar when you're signed in, next to your email, which opens your account settings (change your password, or delete your account). Logging out goes back to Log in.
- There's no "forgot password" option: the app doesn't send email. Keep your password somewhere safe.
- **Lockout:** 5 wrong passwords in a row lock the account for 5 minutes, so a password can't be guessed by trying again and again. While it's locked, Log in says "Too many wrong passwords. Try again in a few minutes." and refuses even the right password. It unlocks on its own, and logging in with the right password before the limit resets the count. Changing your password and deleting your account (which also ask for your password) need you to be signed in already, so they don't count toward it.

**14. Delete account** (account settings, `/identity/account/manage/deleteaccount`)
- **Shows:** a warning with how many outlines (and their sections) and resources, including archived ones and their change history, will be deleted
- **Inputs:** your password, to confirm
- **After deleting:** the account and everything it owns are gone for good, you're signed out (in every browser, not only this one), and you're on Log in with a message saying what was deleted. The wrong password deletes nothing.

**15. Error pages** (any address that goes wrong)
- **Shows:** the status code, a title, and a short message, in the app's own layout, with links to My Outlines and the Resource Library (or Log in, when you're signed out). The address in the browser stays the one you asked for, and the response keeps its real status code.
- **404, We couldn't find that page:** a wrong address (including opening a button-only address, like an arrow button's, directly), a record that was deleted, or someone else's record. These look exactly the same, so the page never shows whether a record exists.
- **400, That didn't go through:** usually a form left open so long it expired. Go back, reload, and try again; nothing was saved.
- **500, Something went wrong on our end:** a crash, with a reference, and never any details of the error. The crash is logged once with the same reference, so it can be found in the logs (see [DEPLOYMENT.md](docs/DEPLOYMENT.md#watching-the-logs)). When running locally (Development), the detailed exception page shows instead.
- **503, The database isn't available right now:** the database didn't answer even after the app waited about 2 minutes for it (usually the hosted database taking unusually long to start up after a quiet spell). Wait a minute and reload; the page tells browsers to try again after 60 seconds. It works even when you're signed in, though checking a sign-in normally reads the database. Also logged with its reference. Like the 500, it shows only when not running locally.
- Any other error code gets a general "Something went wrong" page. Open to everyone, signed in or not; signed-out visitors to an app page still go to Log in first.

### Data

**Outline**
| Field | Type | Rules |
|---|---|---|
| OutlineId | int | primary key |
| Title | string | required, max 200 characters |
| Description | string | optional |
| DateCreated | DateTime | set automatically |
| DateModified | DateTime | updated whenever anything in the outline changes |
| UserId | string? | the account that owns it (foreign key to AspNetUsers); set to the signed-in user when created, never from a form. Empty only for records from before accounts, until the first account claims them |

**Section**
| Field | Type | Rules |
|---|---|---|
| SectionId | int | primary key |
| OutlineId | int | foreign key to Outline |
| Name | string | required, max 100 characters |
| Notes | string | optional |
| Position | int | the section's order in the outline (1, 2, 3...) |

**Resource** (fields all types share)
| Field | Type | Rules |
|---|---|---|
| ResourceId | int | primary key |
| ResourceType | enum | Journal Article, News Article, Media, or Placeholder |
| Title | string | required |
| Description | string | required, max 2,000 characters; a brief description of the resource (around a paragraph) that isn't tied to any outline or section |
| IsArchived | bool | defaults to false; archived resources can't be added to sections until restored |
| DateCreated | DateTime | set automatically |
| DateArchived | DateTime? | set when the resource is archived, cleared when it's restored |
| UserId | string? | the account that owns it (foreign key to AspNetUsers); set to the signed-in user when created, never from a form. Empty only for records from before accounts, until the first account claims them |

**Extra fields for each resource type**
| Type | Fields |
|---|---|
| Journal Article | Authors (required), Year, Journal Name, Volume, Issue, Pages, DOI, URL |
| News Article | Author(s), Publication (required), Date Published, URL |
| Media | Media Kind (image, video, dataset, other), Creator, Source / Publisher, Year, URL |
| Placeholder | no extra fields; the Title is the idea (e.g. "need a bar chart comparing X and Y") and the Description holds the details |

**SectionResource** (links a resource to a section)
| Field | Type | Rules |
|---|---|---|
| SectionResourceId | int | primary key |
| SectionId | int | foreign key to Section |
| ResourceId | int | foreign key to Resource |
| Notes | string | optional; how the resource will be used in this section |
| DateAdded | DateTime | set automatically; resources in a section are listed in the order they were added |

The same resource can't be added to the same section twice (SectionId and ResourceId together must be unique).

**ResourceChange** (the change log, one row per change)
| Field | Type | Rules |
|---|---|---|
| ResourceChangeId | int | primary key |
| ResourceId | int | foreign key to Resource |
| DateChanged | DateTime | set automatically |
| Action | enum | Created, Edited, Archived, or Restored |

**ResourceChangeField** (the fields changed by an edit)
| Field | Type | Rules |
|---|---|---|
| ResourceChangeFieldId | int | primary key |
| ResourceChangeId | int | foreign key to ResourceChange |
| FieldName | string | required; the field that changed, by its name in the code (for example `JournalName`) |
| OldValue | string | the field's value before the edit |
| NewValue | string | the field's value after the edit |

One edit that changes three fields adds one Edited ResourceChange with three ResourceChangeField rows. Fields that didn't change aren't logged. Only Edited changes have field rows.

**ResourceChangeUsage** (the sections the resource was in when the change happened)
| Field | Type | Rules |
|---|---|---|
| ResourceChangeUsageId | int | primary key |
| ResourceChangeId | int | foreign key to ResourceChange |
| OutlineId | int? | the outline the section belonged to; cleared if the outline is later deleted |
| OutlineTitle | string | required; the outline's title at the time of the change |
| SectionId | int? | the affected section; cleared if the section is later deleted |
| SectionName | string | required; the section's name at the time of the change |

When a change is logged, one ResourceChangeUsage row is added for every section the resource is in at that moment. The outline title and section name are copied in, so the log still shows what was affected even if an outline or section is renamed or deleted later. A Created change has no usage rows, because a new resource isn't in any sections yet.

**Resources from before the change log** each get one Created change, dated the resource's own DateCreated, so every resource has a history. The `AddCreatedChanges` migration adds them when it's applied (locally, and on the hosted app at release), and new databases get them for the sample data.

**Relationships**
- An Outline has many Sections.
- A Section has many Resources, and a Resource can be in many Sections. The SectionResource table connects them, which makes this a many-to-many relationship.
- A Resource has many ResourceChanges.
- A ResourceChange has many ResourceChangeFields (for edits) and many ResourceChangeUsages.

**Edit, delete and archive rules**
- Creating, editing, archiving and restoring a resource each add a ResourceChange, saved together with the change itself. An edit also records each changed field, and every change records the sections the resource was in at that moment. An edit that changes nothing adds nothing, and archiving an archived resource or restoring an active one does nothing. Values are stored as text: dates as yyyy-MM-dd, and choices (like Media Kind) by name.
- Editing a resource updates it everywhere it's used.
- The change log can only be added to. Its rows (including field and usage rows) can't be edited or deleted: the database refuses to delete a resource that has a change log, or an entry that has field or usage rows. Deleting an outline or section only clears the OutlineId or SectionId on its usage rows; the copied title and name stay. (The database clears SectionId itself. For OutlineId it can't, because deleting an outline also deletes its sections, and SQL Server won't allow two automatic paths to the same table; so it refuses to delete an outline that usage rows still point to, and the app clears OutlineId in the same save.)
- Resources are never deleted. The app has no delete option for them, and the database is set up so that deleting a section or outline can't remove a resource row.
- The one exception is deleting your account, which deletes everything the account owns, in one transaction, in this order: its resources' change log (field and usage rows, then entries), its section-resource links, sections, outlines, resources (archived ones too), then the account. The database enforces that order: the change log and a link each block deleting their resource, an entry blocks deleting its rows, and an account can't be deleted while it owns records. It's also the one time change log rows are deleted. Records are always deleted, never left without an owner, since the first account takes over records with no owner.
- Deleting a section deletes its SectionResource links. Deleting an outline deletes its sections and their links.
- Archiving a resource sets IsArchived to true. Its existing SectionResource links stay as they are, so outlines that already use it don't change.
- Archived resources are left out of the list on the Add Resource to Section page.
- Restoring a resource sets IsArchived back to false and clears DateArchived. It can then be added to sections again, and its existing links are unchanged.

**Accounts:** stored by ASP.NET Core Identity in its own tables in the same database (AspNetUsers for accounts, plus AspNetRoles, AspNetUserClaims, AspNetUserLogins, AspNetUserTokens, AspNetUserRoles, and AspNetRoleClaims). The app's account class is `ApplicationUser`, which adds a DateCreated (when the account was registered). Passwords are stored only as hashes. AspNetUsers also counts wrong passwords in a row (AccessFailedCount) and records when a lockout ends (LockoutEnd). The app checks a signed-in browser's account on every page load, so if an account is deleted or its password is changed, every other browser signed in to it is signed out at its next page load.

**Owners:** every outline and every resource belongs to one account (UserId). Sections and section-resource links don't need their own: they belong to an outline. A resource's change log belongs to the resource. Accounts can't be deleted while they own records.

**The first account takes over data with no owner.** Records from before accounts existed (the sample data, or a database made before v1.1) have no owner. The first account on the database (the oldest DateCreated; if two match, the lower Id) takes them over the next time it's seen signed in, whether it just registered, logged in, or was already signed in. Accounts that existed before owners were added get the time of that migration as their DateCreated. Once nothing is ownerless, the app stops checking until it restarts.

**Storage plan:** all four resource types go in one Resources table, with a column that records each row's type. Entity Framework Core supports this directly (it's called table-per-hierarchy). The SectionResource table connects sections and resources, and an outline can be loaded with all its sections and their resources in one query.

**Validation:**
- Description is required
- Year must be between 1800 and the current year (checked in the browser as you type, and again on the server)
- URL fields must be valid URLs
- DOI must start with `10.`

### Not in the first version
- Mendeley import and Word export (stretch goals, listed under Planned Integrations above)
- Drag-and-drop reordering (arrow buttons come first)

## Wireframes and Screenshots

Wireframes for three of the main pages, made in draw.io, each followed by a screenshot of the same page in the prototype (with the sample data), then screenshots of Resource Details and the Log in page. The yellow notes beside each wireframe point out which tables and fields that part of the page shows or saves (see [Pages & Data](#pages--data)).

### Outline View

The main screen. Sections are listed in order, with the resources attached to each one underneath.

**Wireframe**

![Outline View wireframe](docs/wireframes/outline-view.drawio.png)

**Prototype**

![Outline View in the prototype](docs/screenshots/outline-view.png)

### Add Resource to Section

Picking a resource from the library to attach to a section, with optional notes on how it will be used there.

**Wireframe**

![Add Resource to Section wireframe](docs/wireframes/add-resource-to-section.drawio.png)

**Prototype**

![Add Resource to Section in the prototype](docs/screenshots/add-resource-to-section.png)

### Resource Library

Every resource in one place, with separate active and archived views. Resources can be archived and restored, but never deleted.

**Wireframe**

![Resource Library wireframe](docs/wireframes/resource-library.drawio.png)

**Prototype**

![Resource Library in the prototype](docs/screenshots/resource-library.png)

### Resource Details

One resource: its fields, the sections that use it, and its change log, newest first. An edit shows each changed field's old and new value, and outlines or sections deleted since keep their old names, marked "(deleted)". Opened with **View** in the Resource Library. There's no wireframe for this page: it was built from the plan in [Pages & Data](#pages--data) (page 7).

![Resource Details page](docs/screenshots/resource-details.png)

### Log in

Where a signed-out visitor lands, from any page. New visitors choose **Register** to create an account. There's no wireframe for this page: it's ASP.NET Core Identity's built-in Log in page, changed to use the app's layout and to leave out the options the app doesn't support (like "forgot password").

![Log in page](docs/screenshots/log-in.png)

## Status

Working prototype with accounts and a change log. These features from the [Pages & Data](#pages--data) plan are built:

- My Outlines, Create / Edit Outline, and the Outline View, with sections that can be added, edited, deleted, and moved up or down
- The Resource Library with all four resource types: create (choose the type, then fill in its fields), view, edit (archived ones too), archive, and restore
- Add Resource to Section, including creating a new resource and coming back with it selected
- Validation for required fields, lengths, years, DOIs, and URLs (years are checked in the browser too), and sample data to try everything out
- Accounts (v1.1): Register, Log in, Log out, change your password, and delete your account. Every page except Log in, Register, and Privacy needs you to be signed in, and everyone sees and changes only their own outlines and resources.
- Error pages in the app's own layout for every error, such as a page that isn't found or a form that expired
- The resource change log (v1.2): every create, edit, archive, and restore of a resource is recorded, with the fields an edit changed and the sections the resource was in
- Resource Details (v1.2): a resource's fields, where it's used, and its change log, opened with View in the Resource Library
- A Privacy page saying what the app stores
- Automated tests for the controllers, validation rules, change log, access rules, account deletion, and the sign-in requirement (see [Running the Tests](#running-the-tests))

Next up: drag-and-drop reordering and keeping what you typed if you're signed out partway through a form (v1.3). See the [Backlog](#backlog).

## Running Locally

Built with ASP.NET Core MVC (.NET 10), Entity Framework Core 10, SQL Server, and Bootstrap 5. Follow the steps for your operating system, then open the app at http://localhost:5161.

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- The EF Core command-line tools: `dotnet tool install --global dotnet-ef`
- SQL Server: Docker on macOS and Linux, or LocalDB on Windows (see below)

### macOS / Linux (Docker)

1. Install [Docker Desktop](https://www.docker.com/products/docker-desktop/) and start SQL Server in a container, choosing a strong password for the `sa` login:

   ```bash
   docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=<your password>" \
     -p 1433:1433 --name research-outline-sql -d mcr.microsoft.com/mssql/server:2022-latest
   ```

2. Create your local settings file from the example, then replace `<your SA password>` in it with the password from step 1. This file is gitignored, so the password stays on your machine.

   ```bash
   cd src/ResearchOutlineBuilder
   cp appsettings.Development.example.json appsettings.Development.json
   ```

3. Build the app (this also downloads its NuGet packages, which `dotnet ef` needs), then create the database and load the sample data:

   ```bash
   dotnet build
   dotnet ef database update
   ```

4. Run the app:

   ```bash
   dotnet run
   ```

5. The first time, choose **Register** in the navbar and create an account. The first account on the database takes over the sample data (and anything made before accounts existed), so register your own account first.

After restarting your computer, start Docker Desktop and then the container (`docker start research-outline-sql`) before running the app.

### Windows (LocalDB)

On Windows the app uses SQL Server LocalDB, so there's no Docker and no settings file to create: the LocalDB connection string is already in `appsettings.json`.

1. Install LocalDB in one of these ways:
   - [Visual Studio 2026](https://visualstudio.microsoft.com/) (the free Community edition works) with the **ASP.NET and web development** workload, which also installs the .NET 10 SDK
   - [SQL Server Express](https://www.microsoft.com/sql-server/sql-server-downloads), choosing **LocalDB** in the installer

2. Build the app, then create the database and load the sample data:

   ```powershell
   cd src\ResearchOutlineBuilder
   dotnet build
   dotnet ef database update
   ```

3. Run the app with `dotnet run`, or open `ResearchOutlineBuilder.slnx` in Visual Studio and press **F5**.

4. The first time, choose **Register** in the navbar and create an account. The first account on the database takes over the sample data (and anything made before accounts existed), so register your own account first.

Docker also works on Windows: follow the macOS / Linux steps in PowerShell, but put the `docker run` command on one line or end its first line with a backtick (`` ` ``) instead of `\`.

### Running the Tests

From the repo root:

```bash
dotnet test
```

The tests are in `tests/ResearchOutlineBuilder.Tests` (xUnit). They don't need Docker, LocalDB, or your local database: each test gets its own **SQLite in-memory** database, built from the app's model with the same sample data, and thrown away when the test ends. The whole suite runs in about 30 seconds.

Most tests call a controller directly, as a signed-in user. Rules that live outside the controllers (the sign-in requirement, the first account taking over data, and the error pages) are tested through **the whole app running in memory** (`TestApp`, ASP.NET Core's `WebApplicationFactory`), with the same middleware, routing, and pages, on the test's SQLite database.

One difference from SQL Server to keep in mind when writing tests: SQLite's text search (`Contains`) matches upper and lower case exactly, while SQL Server ignores case. Tests that search use the same case as the data.

What they cover so far:
- the sample data a new database starts with
- the account rules: password length, uppercase, lowercase, and number; one account per email, whatever its case
- **lockout**, through the whole app: 5 wrong passwords lock the account and even the right password is then refused, fewer just say "Invalid login attempt", the right password before the limit resets the count, another account isn't affected, the lockout ends on its own, an email with no account is always just invalid, and Identity's separate Lockout page stays turned off
- the test helpers: two separate accounts, each owning its own outline, section, resource, and link between them, and a change log entry for the resource (with a field row and a usage row)
- **adding a resource to a section twice at once**: when another request adds it between the check and the save, the second gets "… is already in [section]" instead of a crash, and only the first request's link is saved; any other save failure still shows as an error
- **the change log tables**: deleting a section or outline keeps its usage rows with the ID cleared and the copied name kept, and leaves other rows alone; the database refuses to delete an outline that usage rows still point to, a resource that has a change log, or an entry that has rows; an entry is yours only when its resource is; actions are stored as text
- **the change log**: every action that changes a resource (create, edit, archive, restore) adds exactly one change of the right kind, and every form post on the Resource controller is on that list, so a new one that forgets to log fails the tests; a new resource is Created, dated when it was created, with no sections, and each sample resource starts with a Created change; an edit records only the fields that changed, with old and new values, and an edit that changes nothing, or fails validation, adds nothing; each type's own fields are stored as text (a year, a DOI filled in, a date as yyyy-MM-dd, a cleared field as empty, a Media Kind by name), the same under any language setting; archiving and restoring are recorded (archiving dated when it was archived), and archiving an archived resource or restoring an active one adds nothing; a change records every section the resource is in, across outlines, by outline title and section position, and renaming an outline or section afterward doesn't change what was recorded; and through the whole app, creating, editing, archiving, and restoring a resource builds its history in order
- **validation**: every rule on its model (required fields, including each type's own; optional fields left blank; Outline title up to 200 characters, section name up to 100, and Description up to 2,000, but no longer; Year from 1800 to the current year on journal articles and media, with 1799, next year, 0, and negative years refused; URLs on every type that has one; a DOI that starts with `10.`), with the messages the forms show; an invalid resource form, posted for real, shows the form again with its error and saves nothing, for every type; so does an invalid outline or section (and a blank outline title through the whole app); the Year field on the journal article and media forms carries the range for the browser to check too
- **outlines**: creating one saves it (dates set by the app, not the form) and opens its Outline View; editing changes only the title and description; the Outline View lists sections in order with each section's resources in the order they were added; deleting one deletes its sections and links but keeps the resources
- **sections**: a new section goes at the bottom (number 1 in an empty outline) with its name trimmed and the outline's last-updated date moved; editing changes the name and notes but never the outline or position; deleting one removes its links, keeps the resources, and renumbers the rest; moving up or down swaps it with its neighbor, and moving the top one up or the bottom one down changes nothing
- **the Resource Library's actions**: Create asks for the type first, then shows that type's form; creating saves each of the four types with its own fields, goes back to the page that asked (with the new resource selected) but never to another site; editing saves the fields but never the type, archived state, or dates; archiving keeps the resource in its sections, and the archive page lists where it's used (or goes to the Archived tab if it's already archived); restoring clears it and goes back to the Archived tab
- **Add Resource to Section**: a valid add saves the link with its notes trimmed (blank notes as none) and goes back to the section; an archived resource, or no resource chosen, is refused with its message, keeps what was typed, and saves nothing; the list offers only active resources not already in the section, filtered by type and title, with a new resource selected; editing notes trims or clears them, and removing a resource takes it out of the section but keeps it in the library
- **Resource Details**: the sections that use the resource, grouped by outline; the change log newest first, with only this resource's changes; each changed field by its form's label for every type (and a field that no longer exists by its stored name); a changed date shown the same way as the current one; editing an archived resource is logged like any other edit and leaves it archived; deleted sections and outlines keep their old names and are marked deleted; restoring from the page comes back to it; and through the whole app, every sample resource (all four types) shows, active and archived, with its history, an Edit link that comes back to the page, and Archive or Restore, and a deleted section shows "(deleted)"; and what the page shows after an edit and an outline deleted in the app: the log newest first, the edit's fields by their labels with before and after values ("(blank)" for a cleared field), and the outline's old title with "(deleted)" and no link
- **Resource Library actions**, through the whole app: active rows have View, Edit, and Archive, and archived rows View, Edit, and Restore, under an Actions heading; View opens Resource Details; Edit comes back to the same list, and editing an archived resource from the Archived tab is logged, leaves it archived, and comes back to the Archived tab
- **access rules**: every action that takes an outline, section, link, or resource ID (24 of them, across all four controllers) returns Not Found for someone else's record and changes nothing, and works on your own; someone else's resource can't be added to your section; records with no owner yet aren't found
- **only your own data in lists**: My Outlines (newest first), the Resource Library's list, Active and Archived counts, and search, and Add Resource to Section's list of resources
- **signed out**: 17 pages and 15 form posts send you to Log in (and back to the page afterward) and change nothing; Log in, Register, and Privacy stay open, and Privacy says what the app stores and that deleting your account deletes it
- **deleting an account**: it deletes the account and everything it owns (archived resources, their change log, and Identity's own rows too), leaves everyone else's data exactly as it was, leaves nothing without an owner, and works for an empty account; through the whole app, the wrong password deletes nothing, the right one deletes it all, signs out, and the account can't log in again, another browser signed in to it is signed out too, and Identity's own delete page stays turned off
- **error pages**: an unknown address, someone else's outline (identical to a missing one), a form post to someone else's record, a turned-off Identity page, an expired form, and opening a button-only address each show the styled page with their real status code (404 or 400), signed in or out, and change nothing; a signed-out visitor to an outline still goes to Log in first; a crash on the hosted app (Production) shows the styled 500 page with a reference and no error details, and is logged once with that reference, while Development still shows the detailed exception page; **the database not answering** (even after the retries) shows the 503 page with Retry-After, logged with its reference, when signed out, when signed in, and before the sample data is taken over, and the app works again once the database answers
- owners: new outlines and resources belong to the signed-in user, and a posted form can't choose or change the owner
- the first account taking over data with no owner: the first account (including one made before owners existed) claims it, a later account doesn't, records that already have an owner are left alone, a tie goes to the lower Id, and claiming twice changes nothing; and through the whole app, registering the first account and loading a page gives it the sample data

### Backing Up the Database

Back up your local database before applying new migrations (`dotnet ef database update` after pulling changes), so you can go back if something goes wrong. Replace `<your password>` with your `sa` password.

macOS / Linux (Docker):

```bash
docker exec research-outline-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "<your password>" -C \
  -Q "BACKUP DATABASE [ResearchOutlineBuilder] TO DISK = N'/var/opt/mssql/data/ResearchOutlineBuilder.bak' WITH INIT"
```

Windows (LocalDB), in PowerShell (`sqlcmd` comes with Visual Studio's SQL Server tools, or [install it](https://learn.microsoft.com/sql/tools/sqlcmd/sqlcmd-utility)):

```powershell
sqlcmd -S "(localdb)\mssqllocaldb" -Q "BACKUP DATABASE [ResearchOutlineBuilder] TO DISK = N'$env:USERPROFILE\ResearchOutlineBuilder.bak' WITH INIT"
```

Each backup replaces the last one. To restore it, stop the app, then run the same command with `RESTORE DATABASE [ResearchOutlineBuilder] FROM DISK = N'…' WITH REPLACE` in place of `BACKUP DATABASE … WITH INIT`.

### Starting Over

To reset the database to the sample data, stop the app, then run these from `src/ResearchOutlineBuilder`. This also deletes every account, so you'll register again afterward (the first account takes over the sample data again):

```bash
dotnet ef database drop -f
dotnet ef database update
```

### Project Structure

```
src/ResearchOutlineBuilder/
  Areas/Identity/Pages/  the Log in (with lockout) and Register pages and the account menu, changed from Identity's
                         built-in versions, and the Delete account page
  Controllers/           Outline, Section, SectionResource (links), Resource, Home (Privacy), Error (the one error page)
  Models/DomainModels/   Outline, Section, SectionResource, Resource and its four types, the change log
                         (ResourceChange, ResourceChangeField, ResourceChangeUsage), ApplicationUser (accounts)
  Models/DataLayer/      DbContext, plus one Configure* class per entity (relationships, delete rules, sample data),
                         ChangeLog (records each change to a resource), OwnedBy, AccountDeletion
  Models/ViewModels/     models for the Resource Library, Resource Details, and Add Resource to Section pages
  Models/Validation/     ValidYear attribute
  Models/AccountRules.cs password and email rules for accounts, shared with the tests
  Models/ErrorPages.cs   what the error page says for each status code
  Migrations/            EF Core migrations
  Views/                 Razor views for each controller
tests/ResearchOutlineBuilder.Tests/
  Support/               TestDatabase (an in-memory SQLite database, accounts, two users with their own data,
                         and a snapshot of all the data), SignedInAs and WithForm (make a controller act for a
                         signed-in user posting a form), and TestApp (the whole app in memory on that database,
                         as Development unless a test asks for Production), TestLog (what the app logs), and
                         DatabaseSwitch (makes the database stop answering)
  *Tests.cs              the tests, one file per area
docs/
  DEPLOYMENT.md          how the hosted app is set up and deployed
  wireframes/            draw.io wireframes
  screenshots/           screenshots of the app
scripts/
  release.sh             deploys main to Azure (migrations included) and publishes the GitHub Release
```

## Backlog

Upcoming work is planned in versions and tracked on GitHub. [CONTRIBUTING.md](CONTRIBUTING.md) explains how the versions, sprints, and issues fit together and how work moves through them.

- [Sprint Board](https://github.com/users/tristabug/projects/6/views/2): the current sprint's issues by status
- [Backlog](https://github.com/users/tristabug/projects/6/views/3): planned work not yet in a sprint, grouped by version
- [Milestone Progress](https://github.com/users/tristabug/projects/6/views/4): each version's issues by status
- [Milestones](https://github.com/tristabug/research-outline-builder-app/milestones): percent complete for each version

Versions, in order:

- **[v1.1: Accounts & Login](https://github.com/tristabug/research-outline-builder-app/milestone/4)** (released), so each person has their own outlines and Resource Library
- **[v1.2: Change Log & Resource Details](https://github.com/tristabug/research-outline-builder-app/milestone/1)** (released)
  - Record every create, edit, archive, and restore in a change log (the ResourceChange tables in the plan)
  - A Resource Details page with all of a resource's fields, where it's used, and its change log, plus a View button in the Resource Library
  - Automated tests covering the change log, controllers, and validation rules
- **[v1.3: Drag-and-drop & Draft Saving](https://github.com/tristabug/research-outline-builder-app/milestone/2)**
  - Drag-and-drop reordering of sections, alongside the up/down arrows
  - Keep what you typed in a form if you're signed out partway through it, and bring it back after logging in
- **[v2.0: Reliability & Staging](https://github.com/tristabug/research-outline-builder-app/milestone/6)**, after v1.3 wraps up v1 and before more features
  - A tested way back (a restore drill), warnings before the free tiers run out, an alert when the app is down, and backups older than 7 days
  - Code scanning (CodeQL)
  - A free staging environment that every change and migration runs on before production, tested in a real browser by Playwright
- **[v3.0: Word export](https://github.com/tristabug/research-outline-builder-app/milestone/3)** of an outline as a starting draft (see [Planned Integrations](#planned-integrations-stretch-goals))
- **[v4.0: Mendeley import](https://github.com/tristabug/research-outline-builder-app/milestone/5)** into the Resource Library (see [Planned Integrations](#planned-integrations-stretch-goals)). This comes after login so each user connects their own Mendeley account.

