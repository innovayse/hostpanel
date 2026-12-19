# Workflow: add or fix a translation

1. Admin texts are in `admin/src/locales/<lang>/<area>.json`. Portal texts are in `client/locales/<lang>/`.
   Backend error sentences are in `backend/src/**/Resources/*.resx`.
2. Keep the keys the same as in `en`. Never rename a key just to change a translation.
3. Run the locale tests of the app you changed. `admin/tests/locales` and `client/tests/locales` check that every
   locale has the same keys.
4. The full guides are [Translating Hostpanel](../../docs/en/developers/translating.md) and
   [Add a new language](../../docs/en/developers/add-language.md).
