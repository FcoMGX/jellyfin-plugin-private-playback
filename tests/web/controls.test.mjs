import assert from 'node:assert/strict';
import { test } from 'node:test';
import { setTimeout as wait } from 'node:timers/promises';
import { JSDOM } from 'jsdom';

test('watched actions follow only the current same-origin account across sign-out, failures and delayed answers', async () => {
    const { window } = new JSDOM(`<!doctype html>
        <button class="btnPlaystate">Watched</button>
        <button is="emby-playstatebutton">Card</button>
        <button data-method="markPlayed">List</button>
        <button class="actionSheetMenuItem" data-id="markunplayed">Unwatch</button>
        <button class="actionSheetMenuItem" data-id="markplayed">Watch</button>
        <button class="btnUserRating">Favourite</button>`, { url: 'https://media.example/jellyfin/web/index.html' });
    globalThis.document = window.document;
    globalThis.location = window.location;
    globalThis.addEventListener = window.addEventListener.bind(window);
    let account;
    let requests = 0;
    const both = { HideWatched: true, HideResume: true, HideHistory: true };
    let result = both;
    const url = '/jellyfin/PrivatePlayback/Me/Controls';
    globalThis.ApiClient = {
        getCurrentUserId: () => account,
        getUrl: () => url,
        ajax: async () => {
            requests++;
            return result;
        }
    };
    const refresh = async (id) => {
        account = id;
        document.dispatchEvent(new window.Event('viewshow'));
        await wait(140);
    };
    const hidden = () => document.querySelectorAll('style').length === 1;
    await import('../../src/Jellyfin.Plugin.PrivatePlayback/Configuration/Web/controls.js');
    await refresh(undefined);
    assert.equal(requests, 0);
    await refresh('private');
    assert.ok(hidden());
    assert.match(document.head.textContent, /#recentlyPlayed/);
    for (const button of document.querySelectorAll('button')) {
        const visibility = window.getComputedStyle(button).display;
        assert.equal(visibility === 'none', !button.classList.contains('btnUserRating'));
    }
    result = { ...both, IsIncognito: true };
    await refresh('strict');
    assert.equal(window.getComputedStyle(document.querySelector('.btnUserRating')).display, 'none');
    assert.match(document.head.textContent, /searchSuggestions/);
    assert.match(document.head.textContent, /addtoplaylist/);
    await refresh(undefined);
    assert.ok(!hidden());
    const delayed = Promise.withResolvers();
    result = delayed.promise;
    await refresh('private');
    result = { HideWatched: false, HideResume: false };
    await refresh('normal');
    delayed.resolve(both);
    await wait(10);
    assert.ok(!hidden());
    result = { HideWatched: true, HideResume: false };
    await refresh('custom');
    assert.match(document.head.textContent, /nextUpItemsSection/);
    assert.doesNotMatch(document.head.textContent, /resumableSection/);
    result = { HideWatched: false, HideResume: true };
    await refresh('custom');
    assert.doesNotMatch(document.head.textContent, /nextUpItemsSection/);
    assert.match(document.head.textContent, /resumableSection/);
    result = both;
    await refresh('private');
    assert.ok(hidden());
    const before = requests;
    ApiClient.getUrl = () => 'https://different.example' + url;
    await refresh('private');
    assert.ok(!hidden());
    assert.equal(requests, before);
    ApiClient.getUrl = () => url;
    ApiClient.ajax = async () => { throw new Error('unavailable'); };
    await refresh('private');
    assert.ok(!hidden());
    window.close();
});
