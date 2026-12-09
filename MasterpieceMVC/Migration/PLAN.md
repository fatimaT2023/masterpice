# MVC migration plan

Original is read-only. All writes stay in the independent MVC project.

1. Snapshot original hashes; inventory every page and asset.
2. Preserve template Identity, EF Core context and migrations; separate its layout.
3. Convert all 75 HTML pages to Razor Views and explicit controllers, preserving existing URLs and JS.
4. Use a shared document layout and exact-match shared header/footer partials; preserve asset subfolders.
5. Restore/build/run; request every route, check assets, compare rendered DOM and browser behavior.
6. Recheck original hashes and document limitations.

Do not add domain models or initialize a database during this frontend migration. Existing Identity Code First setup remains available.
