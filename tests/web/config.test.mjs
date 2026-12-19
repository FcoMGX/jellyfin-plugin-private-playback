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

function setup(culture = 'en-GB') {
    const { window } = new JSDOM(html);
    globalThis.document = window.document;
    globalThis.window = window;
    document.documentElement.lang = culture;
    const state = {
        status: { IsActive: true, ServerVersion: '12.4.0.0', Reason: 'Active', ActivityFilterAvailable: true },
        users: [{ Id: id, Name: '<img src=x>' }],
        config: { SchemaVersion: 1, UserPolicies: [{ UserId: storedId, Mode: 'Incognito' }] },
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
            return { AffectedItemCount: 2, ClearedItemCount: 2 };
        }
    };
    const view = document.querySelector('[data-role=page]');
    configure(view);
    const show = async () => {
        view.dispatchEvent(new window.Event('viewshow'));
        await setImmediate();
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
        assert.equal(view.querySelectorAll('article').length, 1);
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
    const [active, stale] = view.querySelectorAll('article');
    assert.ok(stale.querySelector('[data-name=preview]').disabled);
    stale.querySelector('select').value = '0';
    control('mode').value = '2';
    control('mode').dispatchEvent(new window.Event('change'));
    assert.equal(control('customOptions').classList.contains('hide'), false);
    control('recordHistory').checked = false;
    assert.ok(control('clear').disabled);
    control('preview').click();
    await setImmediate();
    assert.ok(!control('clear').disabled);
    window.confirm = () => false;
    control('clear').click();
    assert.ok(state.requests.at(-1).url.endsWith('Preview'));
    window.confirm = text => text.includes(active.querySelector('h3').textContent);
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
    state.config.SchemaVersion = 2;
    await show();
    assert.ok(save.disabled);
    state.config.SchemaVersion = 1;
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
    assert.equal(view.querySelector('#privatePlaybackUsers').textContent, en.NoUsers);
});

test('warns before wiping newly protected accounts and displays incomplete cleanup', async () => {
    const { state, show, control, save, view } = setup();
    state.config.UserPolicies = [];
    state.status.CleanupPending = true;
    await show();
    assert.equal(view.querySelector('#privatePlaybackPending').hidden, false);
    control('mode').value = '3';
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
