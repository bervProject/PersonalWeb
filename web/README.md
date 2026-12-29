# My Personal Web

[![ko-fi](https://www.ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/I2I2YXS8)

## Build Status

| Web workflow | CodeQL | License |
| :---: | :---: | :---: |
| [![Web](https://github.com/bervProject/PersonalWeb/actions/workflows/web.yml/badge.svg)](https://github.com/bervProject/PersonalWeb/actions/workflows/web.yml) | [![CodeQL](https://github.com/bervProject/PersonalWeb/actions/workflows/codeql-analysis.yml/badge.svg)](https://github.com/bervProject/PersonalWeb/actions/workflows/codeql-analysis.yml) | [![FOSSA Status](https://app.fossa.io/api/projects/git%2Bgithub.com%2FbervProject%2Fmy-personal-web.svg?type=shield)](https://app.fossa.io/projects/git%2Bgithub.com%2FbervProject%2Fmy-personal-web?ref=badge_shield) |

## About

The static site of my personal portfolio, created by Bervianto Leo Pratama. It uses Vue 3, Bulma (through Oruga), Vite, and strict TypeScript. Content is read from Supabase. The rest of the repository (admin, data library, migrator, database migrations) is described in the [root README](../README.md).

## Architecture

```mermaid
flowchart LR
    A[Supabase - PostgreSQL + RLS] -->|Data API, anon key, read-only| B[Web - Vue]
    C[Admin - Blazor] -->|service-role key, server only| A
```

The site queries the `api` schema through `@supabase/supabase-js` (`src/services/supabase.ts`). The `api` schema must be an exposed schema in Supabase. Never put the service-role key in this folder.

## Configuration

Copy `.env.example` to `.env.local` and set:

| Variable | Purpose |
| --- | --- |
| `VITE_SUPABASE_URL` | Supabase project URL |
| `VITE_SUPABASE_ANON_KEY` | Public anon key (read-only through Row Level Security) |

Restart the dev server after changing them. Without these values the page is blank, because the Supabase client throws when it loads.

## Development

Run from this folder:

```
yarn install
yarn dev        # dev server
yarn test       # unit tests (Vitest)
yarn lint       # ESLint
yarn build      # type-check and production build
yarn cy:run     # Cypress end-to-end tests
```

## Deployment

The `web.yml` workflow lints, tests, and builds on pull requests. On push to `main` it publishes `dist` to the `gh-pages` branch. Set the `VITE_SUPABASE_URL` and `VITE_SUPABASE_ANON_KEY` repository variables first.

## Release Notes

See in [RELEASE.md](RELEASE.md)

## LICENSE

- The source code is licensed [MIT](http://opensource.org/licenses/mit-license.php).
- The website content is licensed [CC BY NC SA 4.0](http://creativecommons.org/licenses/by-nc-sa/4.0/).

```markdown
Copyright (c) 2018 Bervianto Leo Pratama

MIT License

Permission is hereby granted, free of charge, to any person obtaining
a copy of this software and associated documentation files (the
"Software"), to deal in the Software without restriction, including
without limitation the rights to use, copy, modify, merge, publish,
distribute, sublicense, and/or sell copies of the Software, and to
permit persons to whom the Software is furnished to do so, subject to
the following conditions:

The above copyright notice and this permission notice shall be
included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## License Status

[![FOSSA Status](https://app.fossa.io/api/projects/git%2Bgithub.com%2FbervProject%2Fmy-personal-web.svg?type=large)](https://app.fossa.io/projects/git%2Bgithub.com%2FbervProject%2Fmy-personal-web?ref=badge_large)
