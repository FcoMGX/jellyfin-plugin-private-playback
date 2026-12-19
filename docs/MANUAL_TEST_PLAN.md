# Acceptance checks

Use disposable accounts and media on a separate Jellyfin 12.4 server. Saving a progress-blocking policy deletes existing positions permanently.

1. Install the beta on its original server or use an isolated copy of its schema-1 XML. Keep the GUID and account IDs. Back up, upgrade the server, select the current package in the catalog and restart. Verify version, status and the catalog image.
2. Seed a partially watched movie for two accounts. Include favourites, rating and historic counts. Select Incognito on one account. Cancel the deletion warning, check that nothing changed, then accept it. Check the original account's history and the other account's resume position.
3. Sign into the official server-hosted Web page. Test movie details, list view, multi-selection and card hover. Check the absence of watched actions and Resume for the protected movie. Seek, pause and select another track. In a separate administrator session check the live title and playhead. Stop and reopen the film.
4. Sign out and use the same browser with the normal account. Verify watched actions, Resume, favourites and ratings. Complete an episode and check Next Up. Return to the protected account and reload.
5. Exercise the API directly with `scripts/integration-test.sh`. Check results after restarting and after removing the plugin. Verify normal playback activity, private login events and live sessions.
6. In Custom mode, vary progress, watched status and history independently. Check that the progress warning appears when it is disabled. Compare Incognito with Private history for track choices and dashboard activity.
7. Test a second administrator editing stale settings. Confirm explicit cleanup only on the intended account. Verify that a second preview reports zero affected items.
8. Test the dashboard in the fourteen supported languages. Include keyboard navigation, long names, narrow screens and Arabic and Urdu direction. Check a separately hosted or native client for server-side enforcement even if a watched button appears.

9. Search for a user with a Latin accent, then by ID. Combine filters, reset, navigate with the keyboard and check the empty state. Edit accounts on two pages. Hide one result, cancel deletion, then verify both names before accepting. Reload and verify persisted settings. Check the original state of a third account.
10. Compare the Save button centre with its label in both axes before and after an edit. Check that the three Custom labels align with their hints, checked marks appear correctly and the controls fit a 320 CSS pixel viewport. Repeat in light and dark themes.

Use [test results](TEST_RESULTS.md) for completed checks. This plan also includes exploratory checks outside the release matrix.
