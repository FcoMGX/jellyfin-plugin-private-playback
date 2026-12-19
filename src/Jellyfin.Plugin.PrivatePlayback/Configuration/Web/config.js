const pluginId = 'bb23ffd1-026a-4598-8133-e77ae50ccad7';
const supportedCultures = ['en-GB', 'es-ES', 'pt-PT', 'fr-FR', 'it-IT', 'zh-TW', 'ja-JP', 'ru-RU', 'ko-KR', 'de-DE', 'hi-IN', 'ar-SA', 'bn-BD', 'ur-PK'];

export function selectCulture() {
    const requested = (document.documentElement.lang || 'en-GB').replace('_', '-').toLowerCase();
    const exact = supportedCultures.find(culture => culture.toLowerCase() === requested);
    if (exact) {
        return exact;
    }

    const language = requested.split('-')[0];
    return supportedCultures.find(culture => culture.toLowerCase().startsWith(language + '-')) || 'en-GB';
}

export async function loadStrings() {
    const culture = selectCulture();
    const fetchCulture = requestedCulture => ApiClient.ajax({
        url: ApiClient.getUrl('web/ConfigurationPage', {
            name: `PrivatePlayback.i18n.${requestedCulture}.json`
        }),
        type: 'GET',
        dataType: 'json'
    });
    try {
        const requestedStrings = await fetchCulture(culture);
        if (culture === 'en-GB') {
            return requestedStrings;
        }

        const fallbackStrings = await fetchCulture('en-GB');
        const fallbackKeys = Object.keys(fallbackStrings);
        const isComplete = fallbackKeys.length === Object.keys(requestedStrings).length
            && fallbackKeys.every(key => typeof requestedStrings[key] === 'string' && requestedStrings[key].trim() !== '');
        return isComplete ? requestedStrings : fallbackStrings;
    } catch (error) {
        if (culture === 'en-GB') {
            throw error;
        }

        return fetchCulture('en-GB');
    }
}

function localize(root, strings) {
    root.querySelectorAll('[data-i18n]').forEach(element => {
        const key = element.dataset.i18n;
        if (Object.hasOwn(strings, key)) {
            element.textContent = strings[key];
        }
    });
}

function modeDescription(mode, strings) {
    if (mode === 3) {
        return strings.IncognitoDescription;
    }

    if (mode === 1) {
        return strings.PrivateDescription;
    }

    if (mode === 2) {
        return strings.CustomDescription;
    }

    return strings.NormalDescription;
}

function updateMode(card, strings) {
    const mode = Number(card.querySelector('[data-name="mode"]').value);
    card.querySelector('[data-name="customOptions"]').classList.toggle('hide', mode !== 2);
    card.querySelector('[data-name="modeDescription"]').textContent = modeDescription(mode, strings);
}

function userKey(id) {
    return id.replaceAll('-', '').toLowerCase();
}

function modeValue(value) {
    const names = ['Normal', 'FullPrivate', 'Custom', 'Incognito'];
    const index = names.indexOf(value);
    if (index >= 0) {
        return String(index);
    }
    if (!/^[0-3]$/.test(String(value))) {
        throw new RangeError('Unknown playback policy');
    }
    return String(value);
}

function createUserCard(view, user, policy, strings, missing) {
    const fragment = view.querySelector('#privatePlaybackUserTemplate').content.cloneNode(true);
    const card = fragment.querySelector('.privatePlaybackUser');
    card.dataset.userId = user.Id;
    card.dataset.missing = String(missing);
    card.querySelector('[data-name="userName"]').textContent = user.Name;
    card.querySelector('[data-name="missingUser"]').classList.toggle('hide', !missing);
    const modeSelect = card.querySelector('[data-name="mode"]');
    const modeDescriptionElement = card.querySelector('[data-name="modeDescription"]');
    const idSuffix = user.Id.replaceAll('-', '');
    modeSelect.id = `privatePlaybackMode-${idSuffix}`;
    modeDescriptionElement.id = `privatePlaybackModeDescription-${idSuffix}`;
    modeSelect.setAttribute('aria-describedby', modeDescriptionElement.id);
    card.querySelector('[data-name="modeLabel"]').htmlFor = modeSelect.id;
    modeSelect.value = modeValue(policy?.Mode ?? 0);
    card.querySelector('[data-name="rememberProgress"]').checked = policy?.RememberProgress ?? true;
    card.querySelector('[data-name="rememberWatched"]').checked = policy?.RememberWatched ?? true;
    card.querySelector('[data-name="recordHistory"]').checked = policy?.RecordHistory ?? true;
    modeSelect.addEventListener('change', () => updateMode(card, strings));
    card.querySelector('[data-name="preview"]').addEventListener('click', () => previewCleanup(card, strings));
    card.querySelector('[data-name="clear"]').addEventListener('click', () => clearPlaybackData(card, strings));
    localize(card, strings);
    updateMode(card, strings);
    return fragment;
}

async function requestJson(url, method, body) {
    const request = {
        url: ApiClient.getUrl(url),
        type: method,
        dataType: 'json',
        headers: { accept: 'application/json' }
    };
    if (body !== undefined) {
        request.contentType = 'application/json';
        request.data = JSON.stringify(body);
        request.headers['content-type'] = 'application/json';
    }

    return ApiClient.ajax(request);
}

async function previewCleanup(card, strings) {
    const resultElement = card.querySelector('[data-name="cleanupResult"]');
    const clear = card.querySelector('[data-name="clear"]');
    clear.disabled = true;
    clear.hidden = true;
    resultElement.textContent = strings.Loading;
    try {
        const result = await requestJson(
            `PrivatePlayback/Users/${encodeURIComponent(card.dataset.userId)}/PlaybackData/Preview`,
            'GET');
        clear.disabled = !(result.AffectedItemCount > 0);
        clear.hidden = clear.disabled;
        resultElement.textContent = strings.PreviewResult.replace('{count}', result.AffectedItemCount);
    } catch (error) {
        resultElement.textContent = strings.CleanupError;
    }
}

async function clearPlaybackData(card, strings) {
    const name = card.querySelector('[data-name="userName"]').textContent;
    if (!window.confirm(name + '\n\n' + strings.ConfirmPrompt)) {
        return;
    }

    const resultElement = card.querySelector('[data-name="cleanupResult"]');
    const clear = card.querySelector('[data-name="clear"]');
    clear.disabled = true;
    clear.hidden = true;
    resultElement.textContent = strings.Loading;
    try {
        const result = await requestJson(
            `PrivatePlayback/Users/${encodeURIComponent(card.dataset.userId)}/PlaybackData/Clear`,
            'POST',
            { Confirmation: 'CLEAR_PLAYBACK_DATA' });
        resultElement.textContent = strings.ClearResult.replace('{count}', result.ClearedItemCount);
    } catch (error) {
        resultElement.textContent = strings.CleanupError;
    }
}

function readPolicies(view) {
    return Array.from(view.querySelectorAll('.privatePlaybackUser'))
        .filter(card => card.dataset.missing !== 'true' || Number(card.querySelector('[data-name="mode"]').value) !== 0)
        .map(card => ({
            UserId: card.dataset.userId,
            LastKnownName: card.querySelector('[data-name="userName"]').textContent,
            Mode: Number(card.querySelector('[data-name="mode"]').value),
            RememberProgress: card.querySelector('[data-name="rememberProgress"]').checked,
            RememberWatched: card.querySelector('[data-name="rememberWatched"]').checked,
            RecordHistory: card.querySelector('[data-name="recordHistory"]').checked
        }));
}

function blocksProgress(policy) {
    const mode = modeValue(policy.Mode);
    return mode === '1' || mode === '3' || (mode === '2' && !policy.RememberProgress);
}

function confirmProgressRemoval(previous, updated, strings) {
    const existing = new Set(previous.filter(blocksProgress).map(policy => userKey(policy.UserId)));
    const affected = updated.filter(policy => blocksProgress(policy) && !existing.has(userKey(policy.UserId)));
    return !affected.length || window.confirm([strings.DeleteProgress, ...affected.map(policy => policy.LastKnownName)].join('\n'));
}

function renderUsers(view, users, configuration, status, strings) {
    const container = view.querySelector('#privatePlaybackUsers');
    const policies = new Map(configuration.UserPolicies.map(policy => [userKey(policy.UserId), policy]));
    container.replaceChildren();
    for (const user of users) {
        const key = userKey(user.Id);
        container.appendChild(createUserCard(view, user, policies.get(key), strings, false));
        policies.delete(key);
    }
    for (const policy of policies.values()) {
        const user = { Id: policy.UserId, Name: policy.LastKnownName || policy.UserId };
        container.appendChild(createUserCard(view, user, policy, strings, true));
    }
    if (container.childElementCount === 0) {
        container.textContent = strings.NoUsers;
    }
    for (const card of container.querySelectorAll('.privatePlaybackUser')) {
        card.querySelector('details').hidden = card.dataset.missing === 'true';
        card.querySelector('[data-name="preview"]').disabled = card.dataset.missing === 'true';
        card.querySelector('option[value="3"]').disabled = !status.ActivityFilterAvailable;
    }
}

async function checkReportingPlugins(view) {
    const reports = view.querySelector('#privatePlaybackReports');
    reports.hidden = true;
    const list = reports.querySelector('ul');
    list.replaceChildren();
    const plugins = await ApiClient.getInstalledPlugins().catch(() => []);
    for (const plugin of plugins) {
        if (plugin.Status === 'Active' && /playback[ _-]?reporting|trakt|webhook|last[ .]?fm/i.test(plugin.Name)) {
            const item = document.createElement('li');
            item.textContent = plugin.Name;
            list.appendChild(item);
        }
    }
    reports.hidden = list.childElementCount === 0;
}

export default function (view) {
    const form = view.querySelector('#privatePlaybackConfigurationForm');
    const save = form.querySelector('button[type="submit"]');
    const message = view.querySelector('#privatePlaybackStatus');
    const reason = view.querySelector('#privatePlaybackStatusReason');
    let strings;
    let original;

    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (save.disabled) {
            return;
        }
        save.disabled = true;
        Dashboard.showLoadingMsg();
        try {
            const current = await ApiClient.getPluginConfiguration(pluginId);
            if (JSON.stringify(current) !== original) {
                Dashboard.alert(strings.ChangedElsewhere);
                return;
            }
            const updated = readPolicies(view);
            if (!confirmProgressRemoval(current.UserPolicies, updated, strings)) {
                save.disabled = false;
                return;
            }
            current.UserPolicies = updated;
            const result = await ApiClient.updatePluginConfiguration(pluginId, current);
            Dashboard.processPluginConfigurationUpdateResult(result);
            await refresh();
        } catch {
            Dashboard.alert(strings.SaveError);
            save.disabled = false;
        } finally {
            Dashboard.hideLoadingMsg();
        }
    });

    async function refresh() {
        save.disabled = true;
        message.textContent = '';
        reason.textContent = '';
        view.querySelector('#privatePlaybackUsers').replaceChildren();
        Dashboard.showLoadingMsg();
        try {
            strings = await loadStrings();
            view.lang = selectCulture();
            view.dir = ['ar-SA', 'ur-PK'].includes(view.lang) ? 'rtl' : 'ltr';
            localize(view, strings);
            const [configuration, users, status] = await Promise.all([
                ApiClient.getPluginConfiguration(pluginId),
                ApiClient.getUsers(),
                requestJson('PrivatePlayback/Status', 'GET'),
                checkReportingPlugins(view)
            ]);
            view.querySelector('#privatePlaybackPending').hidden = !status.CleanupPending;
            const detail = status.IsActive && status.ActivityFilterAvailable ? '' : status.Reason;
            reason.textContent = [detail, strings.ServerVersion, status.ServerVersion].join(' ').trim();
            message.textContent = status.IsActive ? strings.EnforcementActive : strings.EnforcementInactive;
            if (configuration.SchemaVersion !== 1 || !status.IsActive) {
                return;
            }
            renderUsers(view, users, configuration, status, strings);
            original = JSON.stringify(configuration);
            save.disabled = false;
        } catch {
            message.textContent = strings?.LoadError || 'Unable to load Private Playback.';
        } finally {
            Dashboard.hideLoadingMsg();
        }
    }

    view.addEventListener('viewshow', refresh);
}
