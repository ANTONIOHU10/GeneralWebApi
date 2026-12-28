# Frontend

The site of Accordo: Angular 19 with standalone components, in English, Italian, Spanish and Chinese, with a light and a dark theme.

## Technology

| For | Used |
|---|---|
| Framework | Angular 19, TypeScript 5.7, RxJS. New components use signals and `OnPush` |
| Components | a kit of its own (`app-base-*`, see [Base_Components.md](Base_Components.md)), with the overlays of Angular CDK |
| Styles | SCSS with CSS variables, see [STYLE_ARCHITECTURE.md](STYLE_ARCHITECTURE.md) |
| State | signals and services; NgRx only for employees, departments and positions |
| Charts | SVG, without a library |
| Tests | Vitest for units, Playwright from end to end |
| Quality | ESLint, Prettier, Husky and Commitlint on every commit |

## Structure

```
src/app/
├── core/               services, interceptors, guards, configuration
├── Shared/components/  the component kit, header, sidebar
├── features/           one folder for each area
├── layout/             frame of the public and the private pages
├── store/              NgRx for employees, departments and positions
├── contracts/          models of the API
├── app.routes.ts       login and other public pages
└── private.routes.ts   everything behind the login
```

## Loading of the pages

The login page downloads only what it needs. Each page is a file of its own (`loadComponent`), and the others are downloaded in the background once the first page is shown.

After a deployment the files of the old version are gone. When a page that is still open needs one of them, `handlePageLoadError` loads the address again once, with the new version. This works because the API sends `index.html` with `no-cache`, and only files with a hash in the name are kept for long.

## Start

Needs Node.js 20 or later and the API on port 7297 (profile `Accordo-Test`).

```bash
cd GeneralWebApi/Frontend/general-frontend
npm install
npm start              # http://localhost:4200
npm run build
npm run lint
npm run format
npm test               # unit tests, npm run test:watch while working
npm run e2e            # end-to-end tests, need Docker
```

The address of the API and the name of the application come from `/app-config` at the start, or else from `src/environments`.

## Errors and connection

- The access token is renewed automatically. When several requests get a 401 at the same time, it is renewed once (`auth.interceptor.ts`).
- When the backend cannot be reached, a failed page load leads to `/service-unavailable` (`ConnectionService`); failed saves stay on the page. Mark polling requests with `BACKGROUND_REQUEST`.

## Which service to use

- **ActionService**: direct HTTP operations that need confirmation, loading and notifications.
- **OperationNotificationService**: operations run through NgRx facades (`operationInProgress$`). Set `autoShowLoading: false` when combining it with `ActionService`.
- **DialogService**: standalone confirmation dialogs; returns an Observable.
- **LoadingService**: manual global loading state.

For pages, use `app-base-private-page-container` for the layout and `BaseAsyncStateComponent` for loading, error and empty states.

## Tests

- **Unit tests**: the `*.spec.ts` files are beside the code they test, for logic that is easy to get wrong: working days and dates, renewal of the session, form rules, calculations, and whether all languages have the same texts.
- **End-to-end tests**: in `e2e/`. They run the main workflows in a real browser with the real API and a temporary database.
