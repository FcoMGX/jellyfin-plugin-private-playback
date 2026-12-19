import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { setImmediate } from 'node:timers/promises';
import { JSDOM } from 'jsdom';
import configure, { loadStrings, selectCulture } from '../../src/Jellyfin.Plugin.PrivatePlayback/Configuration/Web/config.js';

const root = new URL('../../src/Jellyfin.Plugin.PrivatePlayback/', import.meta.url);
const html = readFileSync(new URL('Configuration/Web/config.html', root), 'utf8');
const readStrings = culture => JSON.parse(readFileSync(new URL('Localization/resources/' + culture + '.json', root), 'utf8'));
const id = 'ab112233445566778899001122334455';
const storedId = 'AB112233-4455-6677-8899-001122334455';
const en = readStrings('en-GB');

function openEditor(row) {
    const details = row.querySelector('details');
    details.open = true;
    details.dispatchEvent(new window.Event('toggle'));
    return row;
}

function change(input, value) {
    input.value = value;
    input.dispatchEvent(new window.Event(input.type === 'search' ? 'input' : 'change'));
}

function setup(culture = 'en-GB') {
    const { window } = new JSDOM(html);
    globalThis.document = window.document;
    globalThis.window = window;
    document.documentElement.lang = culture;
    const state = {
        status: { IsActive: true, ServerVersion: '12.4.0.0', Reason: 'Active', ActivityFilterAvailable: true },
        users: [{ Id: id, Name: '<img src=x>' }],
        config: { SchemaVersion: 2, UserPolicies: [{ UserId: storedId, Mode: 'Incognito' }] },
        alerts: [], saves: [], requests: []
    };
    globalThis.Dashboard = {
        showLoadingMsg() {}, hideLoadingMsg() {}, processPluginConfigurationUpdateResult() {},
        alert(text) { state.alerts.push(text); }
    };
    globalThis.ApiClient = {
        getUrl: (path, query) => query?.name || path,
        getPluginConfiguration: async () => structuredClone(state.config),
        getUsers: async () => state.users,
        getInstalledPlugins: async () => [],
        async updatePluginConfiguration(plugin, value) {
            assert.equal(plugin, 'bb23ffd1-026a-4598-8133-e77ae50ccad7');
            state.saves.push(value);
            state.config = value;
        },
        async ajax({ url, data }) {
            state.requests.push({ url, data });
            if (url.endsWith('.json')) {
                return readStrings(url.split('.')[2]);
            }
            if (url.endsWith('Status')) {
                return state.status;
            }
            return { UserId: storedId, AffectedItemCount: 2, ClearedItemCount: 2 };
        }
    };
    const view = document.querySelector('[data-role=page]');
    // jsdom does not implement modal forms. Simulate a user reviewing and closing the dialog.
    const review = view.querySelector('#ppReview');
    review.showModal = () => {
        const warning = [review.querySelector('p').textContent, ...Array.from(review.querySelectorAll('li'), row => row.textContent)];
        review.returnValue = window.confirm(warning.join('\n')) ? 'save' : 'cancel';
        review.dispatchEvent(new window.Event('close'));
    };
    configure(view);
    const show = async (expand = true) => {
        view.dispatchEvent(new window.Event('viewshow'));
        await setImmediate();
        if (expand) {
            view.querySelectorAll('.privatePlaybackUser').forEach(openEditor);
        }
    };
    const control = key => view.querySelector('[data-name="' + key + '"]');
    return { state, view, show, control, save: view.querySelector('[type=submit]') };
}

test('normalises locales and recovers from missing or incomplete dictionaries', async () => {
    setup();
    for (const [requested, expected] of [['pt_PT', 'pt-PT'], ['zh-Hant-TW', 'zh-TW'], ['ja', 'ja-JP'], ['', 'en-GB'], ['xx', 'en-GB']]) {
        document.documentElement.lang = requested;
        assert.equal(selectCulture(), expected);
    }
    const original = ApiClient.ajax;
    ApiClient.ajax = async request => {
        if (request.url.includes('es-ES')) {
            throw new Error('missing');
        }
        return request.url.includes('pt-PT') ? { Title: '' } : original(request);
    };
    for (const culture of ['es-ES', 'pt-PT']) {
        document.documentElement.lang = culture;
        assert.deepEqual(await loadStrings(), en);
    }
});

for (const culture of ['en-GB', 'es-ES', 'pt-PT', 'fr-FR', 'it-IT', 'zh-TW', 'ja-JP', 'ru-RU', 'ko-KR', 'de-DE', 'hi-IN', 'ar-SA', 'bn-BD', 'ur-PK']) {
    test('renders ' + culture + ' and preserves named modes and equivalent user IDs', async () => {
        const { view, show, control, save, state } = setup(culture);
        assert.ok(save.disabled);
        await show();
        assert.equal(view.lang, culture);
        assert.equal(view.dir, ['ar-SA', 'ur-PK'].includes(culture) ? 'rtl' : 'ltr');
        assert.equal(view.querySelectorAll('.privatePlaybackUser').length, 1);
        assert.equal(control('mode').value, '3');
        assert.equal(control('modeLabel').control, control('mode'));
        assert.equal(control('modeDescription').textContent, readStrings(culture).IncognitoDescription);
        assert.equal(view.querySelector('img'), null);
        save.click();
        await setImmediate();
        assert.equal(state.saves[0].UserPolicies[0].Mode, 3);
    });
}

test('custom fields, stale user removal and preview before explicit cleanup', async () => {
    const { state, show, save, control, view } = setup();
    state.config.UserPolicies.push({ UserId: 'stale', Mode: 1 });
    await show();
    const [active, stale] = view.querySelectorAll('.privatePlaybackUser');
    assert.ok(stale.querySelector('[data-name=preview]').disabled);
    change(stale.querySelector('select'), '0');
    control('mode').value = '2';
    control('mode').dispatchEvent(new window.Event('change'));
    assert.equal(control('customOptions').classList.contains('hide'), false);
    control('recordHistory').click();
    assert.ok(control('clear').disabled);
    control('preview').click();
    await setImmediate();
    assert.ok(!control('clear').disabled);
    window.confirm = () => false;
    control('clear').click();
    assert.ok(state.requests.at(-1).url.endsWith('Preview'));
    window.confirm = text => text.includes(active.querySelector('bdi').textContent);
    control('clear').click();
    await setImmediate();
    assert.equal(state.requests.at(-1).url, 'PrivatePlayback/Users/' + id + '/PlaybackData/Clear');
    assert.equal(JSON.parse(state.requests.at(-1).data).Confirmation, 'CLEAR_PLAYBACK_DATA');
    assert.ok(control('clear').disabled);
    save.click();
    await setImmediate();
    assert.equal(state.saves[0].UserPolicies.length, 1);
    assert.equal(state.saves[0].UserPolicies[0].RecordHistory, false);
});

test('refuses to overwrite a newer setting, invalid schema, inactive service or incomplete page', async () => {
    const { state, show, save, view } = setup();
    await show();
    state.config.UserPolicies = [];
    save.click();
    await setImmediate();
    assert.deepEqual(state.alerts, [en.ChangedElsewhere]);
    state.config.SchemaVersion = 3;
    await show();
    assert.ok(save.disabled);
    state.config.SchemaVersion = 2;
    state.status.IsActive = false;
    await show();
    assert.ok(save.disabled);
    state.status.IsActive = true;
    state.config.UserPolicies = [{ UserId: id, Mode: 'Unknown' }];
    await show();
    assert.ok(save.disabled);
    assert.equal(view.querySelector('#privatePlaybackStatus').textContent, en.LoadError);
    assert.equal(state.saves.length, 0);
});

test('warns about active reporting plugins without rendering markup', async () => {
    const { show, view } = setup();
    ApiClient.getInstalledPlugins = async () => [
        { Name: 'Playback Reporting', Status: 'Active' },
        { Name: 'Trakt', Status: 'Disabled' },
        { Name: '<img> Webhook', Status: 'Active' },
        { Name: 'AudioDB', Status: 'Active' }
    ];
    await show();
    const warning = view.querySelector('aside');
    assert.equal(warning.hidden, false);
    assert.deepEqual([...warning.querySelectorAll('li')].map(item => item.textContent), ['Playback Reporting', '<img> Webhook']);
    assert.equal(warning.querySelector('img'), null);
    ApiClient.getInstalledPlugins = async () => { throw new Error('failed'); };
    await show();
    assert.ok(warning.hidden);
});

test('failed cleanup and save requests remain visible and require another preview', async () => {
    const { show, state, control, save } = setup();
    await show();
    const original = ApiClient.ajax;
    ApiClient.ajax = async () => { throw new Error('offline'); };
    control('preview').click();
    await setImmediate();
    assert.equal(control('cleanupResult').textContent, en.CleanupError);
    assert.ok(control('clear').disabled);
    ApiClient.ajax = original;
    control('preview').click();
    await setImmediate();
    window.confirm = () => true;
    ApiClient.ajax = async () => { throw new Error('offline'); };
    control('clear').click();
    await setImmediate();
    assert.ok(control('clear').hidden);
    assert.equal(control('cleanupResult').textContent, en.CleanupError);
    ApiClient.updatePluginConfiguration = ApiClient.ajax;
    save.click();
    await setImmediate();
    assert.deepEqual(state.alerts, [en.SaveError]);
    assert.ok(!save.disabled);
    await show();
    assert.ok(save.disabled);
});

test('handles empty installations and exposes limited activity support', async () => {
    const { show, state, control, view } = setup();
    state.status.ActivityFilterAvailable = false;
    state.config.UserPolicies = [];
    await show();
    assert.ok(control('mode').querySelector('[value="3"]').disabled);
    state.users = [];
    await show();
    assert.equal(view.querySelector('#ppEmpty').textContent, en.NoUsers);
});

test('warns before wiping newly protected accounts and displays incomplete cleanup', async () => {
    const { state, show, control, save, view } = setup();
    state.config.UserPolicies = [];
    state.status.CleanupPending = true;
    await show();
    assert.equal(view.querySelector('#privatePlaybackPending').hidden, false);
    change(control('mode'), '3');
    window.confirm = () => false;
    save.click();
    await setImmediate();
    assert.equal(state.saves.length, 0);
    assert.equal(save.disabled, false);
    window.confirm = text => text.includes(en.DeleteProgress) && text.includes(state.users[0].Name);
    save.click();
    await setImmediate();
    assert.equal(state.saves.length, 1);
});

test('combines name, ID, draft mode, role and availability without submitting the form', async () => {
    const { state, view, show, control } = setup('es-ES');
    state.users = [
        { Id: id, Name: 'Álvaro Pérez', Policy: { IsAdministrator: true } },
        { Id: 'disabled', Name: 'Álvaro 2', Policy: { IsDisabled: true } },
        { Id: 'hindi', Name: 'माला' }
    ];
    state.config.UserPolicies.push({ UserId: 'stale', LastKnownName: 'Former user', Mode: 1 });
    await show(false);
    const query = view.querySelector('#ppQuery');
    const role = view.querySelector('#ppAccount');
    const mode = view.querySelector('#ppPolicy');
    const reset = view.querySelector('#ppReset');
    const names = () => [...view.querySelectorAll('bdi')].map(bdi => bdi.textContent);
    assert.equal(query.form, null);
    assert.equal(reset.hidden, true);
    assert.equal(control('mode'), null);
    change(query, '  AlVaRo ');
    assert.deepEqual(names(), ['Álvaro 2', 'Álvaro Pérez']);
    change(role, 'admin');
    assert.deepEqual(names(), ['Álvaro Pérez']);
    change(mode, '0');
    assert.equal(view.querySelector('#ppEmpty').hidden, false);
    assert.equal(view.querySelector('#ppResults').textContent, 'Usuarios: 0 de 4');
    change(role, 'disabled');
    assert.deepEqual(names(), ['Álvaro 2']);
    reset.click();
    assert.equal(document.activeElement, query);
    assert.equal(names().length, 4);
    change(query, storedId);
    assert.deepEqual(names(), ['Álvaro Pérez']);
    change(query, 'मला');
    assert.equal(names().length, 0);
    change(query, 'माला');
    assert.deepEqual(names(), ['माला']);
    change(query, '');
    change(role, 'missing');
    assert.deepEqual(names(), ['Former user']);
    assert.equal(state.saves.length, 0);
});

test('bounds rendering, retains edits across pages and confirms hidden users before saving', async () => {
    const { state, view, control, show, save } = setup();
    state.users = Array.from({ length: 2500 }, (_, i) => ({ Id: 'id' + i, Name: 'Test ' + i }));
    state.config.UserPolicies = [{ UserId: 'id2000', Mode: 'FullPrivate' }, { UserId: 'id103', Mode: 0 }];
    await show(false);
    const next = view.querySelector('#ppNext');
    const prev = view.querySelector('#ppPrev');
    const first = () => openEditor(view.querySelector('.privatePlaybackUser'));
    const query = view.querySelector('#ppQuery');
    assert.equal(view.querySelectorAll('li.privatePlaybackUser').length, 10);
    assert.equal(view.querySelectorAll('.ppEditor').length, 0);
    assert.equal(view.querySelector('#ppPage').textContent, 'Page 1 of 250');
    assert.ok(prev.disabled);
    change(first().querySelector('select'), '2');
    control('rememberProgress').click();
    next.click();
    assert.equal(document.activeElement, view.querySelector('#privatePlaybackUsers summary'));
    assert.equal(control('userName').textContent, 'Test 10');
    change(first().querySelector('select'), '3');
    prev.click();
    first();
    assert.equal(control('mode').value, '2');
    assert.equal(control('rememberProgress').checked, false);
    change(view.querySelector('#ppAccount'), 'changed');
    assert.equal(view.querySelectorAll('bdi').length, 2);
    assert.ok(view.querySelector('#ppPagination').hidden);
    assert.match(view.querySelector('#ppPendingCount').textContent, /2/);
    change(query, 'not found');
    const warnings = [];
    window.confirm = text => { warnings.push(text); return warnings.length === 2; };
    save.click();
    await setImmediate();
    assert.equal(state.saves.length, 0);
    assert.ok(warnings[0].startsWith(en.DeleteProgress + '\nTest 0 — ' + en.ClearRememberProgress + '\nTest 10 — '));
    assert.ok(warnings[0].endsWith(en.ClearPersonalMarks));
    save.click();
    await setImmediate();
    assert.deepEqual(state.saves[0].UserPolicies.map(p => [p.UserId, p.Mode]),
        [['id0', 2], ['id10', 3], ['id103', 0], ['id2000', 1]]);
    assert.equal(state.saves[0].UserPolicies[0].RememberProgress, false);
    assert.equal(view.querySelector('#ppPendingCount').textContent, '');
    assert.equal(query.value, 'not found');
});

test('links every checkbox to a separate hint, keeps one editor per row and tracks reversions', async () => {
    const { state, view, control, show } = setup();
    state.users.push({ Id: 'second', Name: 'User' });
    await show();
    openEditor(view.querySelector('.privatePlaybackUser'));
    assert.equal(view.querySelectorAll('.ppEditor').length, 2);
    const hints = new Set();
    for (const input of view.querySelectorAll('input[type=checkbox]')) {
        const label = input.labels[0];
        assert.equal(label.children.length, 2);
        assert.equal(label.lastElementChild.tagName, 'SPAN');
        assert.equal(label.nextElementSibling.id, input.getAttribute('aria-describedby'));
        hints.add(label.nextElementSibling.id);
    }
    assert.equal(hints.size, 6);
    change(control('mode'), '2');
    control('rememberWatched').click();
    assert.ok(view.querySelector('.ppDirty'));
    control('rememberWatched').click();
    change(control('mode'), '3');
    assert.equal(view.querySelector('.ppDirty'), null);
});

test('retains the selected page and recomputes filters after save', async () => {
    const { state, view, show, save } = setup();
    state.users = Array.from({ length: 11 }, (_, i) => ({ Id: 'id' + i, Name: 'User ' + i }));
    state.config.UserPolicies = [];
    await show(false);
    change(view.querySelector('#ppPolicy'), '0');
    const next = view.querySelector('#ppNext');
    next.click();
    assert.ok(next.disabled);
    const last = openEditor(view.querySelector('.privatePlaybackUser'));
    change(last.querySelector('select'), '2');
    assert.ok(last.isConnected);
    save.click();
    await setImmediate();
    assert.equal(state.saves[0].UserPolicies.length, 1);
    assert.equal(view.querySelector('#ppResults').textContent, 'Users: 10 of 11');
    assert.ok(view.querySelector('#ppPagination').hidden);
});

test('short names do not match hexadecimal fragments and a new view clears the previous search', async () => {
    const { state, view, show, control } = setup();
    state.users.push({ Id: 'bea11111123456789000111122223333', Name: 'Alex' }, { Id: 'other', Name: 'Bea' });
    await show(false);
    const query = view.querySelector('#ppQuery');
    change(query, 'Bea');
    assert.equal(control('userName').textContent, 'Bea');
    assert.equal(view.querySelectorAll('bdi').length, 1);
    change(query, 'bea11111');
    assert.equal(control('userName').textContent, 'Alex');
    await show(false);
    assert.equal(query.value, '');
    assert.equal(view.querySelectorAll('bdi').length, 3);
});

test('accepts only a valid preview for the selected account and waits for completion', async () => {
    const { show, control } = setup();
    await show();
    const preview = control('preview');
    const clear = control('clear');
    for (const response of [{ UserId: 'other', AffectedItemCount: 2 }, { UserId: id, AffectedItemCount: -1 }]) {
        ApiClient.ajax = async () => response;
        preview.click();
        assert.equal(preview.disabled, true);
        await setImmediate();
        assert.equal(control('cleanupResult').textContent, en.CleanupError);
        assert.equal(preview.disabled, false);
        assert.equal(clear.hidden, true);
    }
    ApiClient.ajax = async () => ({ UserId: id, AffectedItemCount: 0 });
    preview.click();
    await setImmediate();
    assert.equal(clear.disabled, true);
    assert.equal(control('cleanupResult').textContent, en.PreviewResult.replace('{count}', '0'));
});

test('switching back from a temporary custom edit does not modify hidden settings', async () => {
    const { show, control, view, state, save } = setup();
    await show();
    change(control('mode'), '2');
    control('recordHistory').click();
    change(control('mode'), '3');
    assert.equal(view.querySelector('.ppDirty'), null);
    save.click();
    await setImmediate();
    assert.equal(state.saves[0].UserPolicies[0].RecordHistory, true);
    assert.equal(state.saves[0].UserPolicies[0].Mode, 3);
});

test('late directory reads and pending saves cannot overwrite a newer view', async () => {
    const { state, view, show, control, save } = setup();
    let finish;
    ApiClient.getUsers = () => new Promise(resolve => { finish = resolve; });
    await show(false);
    ApiClient.getUsers = async () => state.users;
    await show(false);
    finish([{ Id: 'older', Name: 'Old session' }]);
    await setImmediate();
    assert.equal(control('userName').textContent, state.users[0].Name);
    const original = ApiClient.getPluginConfiguration;
    ApiClient.getPluginConfiguration = () => new Promise(resolve => { finish = resolve; });
    save.click();
    view.querySelector('form').dispatchEvent(new window.Event('submit'));
    ApiClient.getPluginConfiguration = original;
    await show(false);
    finish(structuredClone(state.config));
    await setImmediate();
    assert.equal(state.saves.length, 0);
    assert.ok(!save.disabled);
});

test('first and last navigate ten-row pages and expose accessible labels', async () => {
    const { state, view, show, control } = setup('es-ES');
    state.users = Array.from({ length: 31 }, (_, i) => ({ Id: 'id' + i, Name: 'User ' + i }));
    state.config.UserPolicies = [];
    await show(false);
    const first = view.querySelector('#ppFirst');
    const last = view.querySelector('#ppLast');
    assert.ok(first.disabled);
    assert.ok(last.getAttribute('aria-label'));
    last.click();
    assert.equal(control('userName').textContent, 'User 30');
    assert.ok(last.disabled);
    first.click();
    assert.equal(control('userName').textContent, 'User 0');
    assert.equal(view.querySelectorAll('li.privatePlaybackUser').length, 10);
});

test('an upgrade never clears marks silently and only asks once', async () => {
    const { state, view, show, save } = setup();
    state.config.SchemaVersion = 1;
    await show();
    assert.equal(view.querySelector('#ppMigration').hidden, false);
    const prompts = [];
    window.confirm = text => { prompts.push(text); return prompts.length > 1; };
    save.click();
    await setImmediate();
    assert.equal(state.saves.length, 0);
    assert.ok(prompts[0].includes(en.ClearPersonalMarks));
    assert.ok(prompts[0].includes(en.ClearRecordHistory));
    assert.ok(!prompts[0].includes(en.ClearRememberProgress));
    save.click();
    await setImmediate();
    assert.equal(state.config.SchemaVersion, 2);
    assert.ok(view.querySelector('#ppMigration').hidden);
    save.click();
    await setImmediate();
    assert.equal(prompts.length, 2);
});

test('custom changes confirm only the newly disabled data even with resume enabled', async () => {
    const { state, show, save, control } = setup();
    state.config.UserPolicies = [];
    await show();
    change(control('mode'), '2');
    control('rememberWatched').click();
    let prompt;
    window.confirm = text => { prompt = text; return false; };
    save.click();
    await setImmediate();
    assert.ok(prompt.endsWith(en.ClearRememberWatched));
    assert.ok(!prompt.includes(en.ClearPersonalMarks));
    assert.equal(state.saves.length, 0);
});

test('large deletion reviews show every account and Escape cancels a previous approval', async () => {
    const { state, view, show, save } = setup();
    state.config.SchemaVersion = 1;
    state.users = Array.from({ length: 300 }, (_, i) => ({ Id: 'id' + i, Name: 'Account ' + i }));
    state.config.UserPolicies = state.users.map(user => ({ UserId: user.Id, Mode: 3 }));
    await show(false);
    const review = view.querySelector('#ppReview');
    review.showModal = () => {};
    review.returnValue = 'save';
    save.click();
    await setImmediate();
    assert.equal(review.querySelectorAll('li').length, 300);
    assert.equal(review.querySelector('li:last-child bdi').textContent, 'Account 299');
    review.dispatchEvent(new window.Event('close'));
    await setImmediate();
    assert.equal(state.saves.length, 0);
    assert.ok(!save.disabled);
});
