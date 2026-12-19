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

const pageSize = 10;
const modeNames = ['ShortNormal', 'ModePrivate', 'ModeCustom', 'ModeIncognito'];
const options = ['RememberProgress', 'RememberWatched', 'RecordHistory'];

function searchText(value) {
    // Fold common Latin accents without dropping vowel marks from other scripts.
    return value.normalize('NFD').toLowerCase().replace(/(\p{Script=Latin})\p{M}+/gu, '$1').normalize('NFC');
}

function account(user, saved, missing) {
    const policy = {
        UserId: user.Id,
        LastKnownName: user.Name,
        Mode: Number(modeValue(saved?.Mode ?? 0)),
        RememberProgress: saved?.RememberProgress ?? true,
        RememberWatched: saved?.RememberWatched ?? true,
        RecordHistory: saved?.RecordHistory ?? true
    };
    return {
        policy, initial: { ...policy }, missing, stored: Boolean(saved),
        name: searchText(user.Name), key: userKey(user.Id),
        admin: Boolean(user.Policy?.IsAdministrator),
        disabled: Boolean(user.Policy?.IsDisabled),
        changed: false
    };
}

function accountsFor(users, configuration, culture) {
    const policies = new Map(configuration.UserPolicies.map(policy => [userKey(policy.UserId), policy]));
    const accounts = users.map(user => {
        const key = userKey(user.Id);
        const entry = account(user, policies.get(key), false);
        policies.delete(key);
        return entry;
    });
    const collator = new Intl.Collator(culture, { numeric: true, sensitivity: 'base' });
    accounts.sort((a, b) => collator.compare(a.policy.LastKnownName, b.policy.LastKnownName));
    for (const saved of policies.values()) {
        accounts.push(account({ Id: saved.UserId, Name: saved.LastKnownName || saved.UserId }, saved, true));
    }
    return accounts;
}

function readPolicies(accounts) {
    return accounts.filter(entry => entry.policy.Mode !== 0 || (entry.stored && !entry.missing))
        .map(({ policy, initial }) => policy.Mode === 2 ? { ...policy } : { ...initial, Mode: policy.Mode });
}

function summarize(row, entry, strings) {
    const roles = [];
    if (entry.admin) {
        roles.push(strings.Admin);
    }
    if (entry.disabled) {
        roles.push(strings.Disabled);
    }
    if (entry.missing) {
        roles.push(strings.Missing);
    }
    if (entry.changed) {
        roles.push(strings.Changed);
    }
    row.querySelector('[data-name="roles"]').textContent = roles.join(' · ');
    row.querySelector('[data-name="summaryMode"]').textContent = strings[modeNames[entry.policy.Mode]];
}

function setMode(panel, entry, strings) {
    const mode = entry.policy.Mode;
    const description = panel.querySelector('[data-name="modeDescription"]');
    description.textContent = modeDescription(mode, strings);
    description.hidden = mode === 2;
    panel.querySelector('[data-name="customOptions"]').classList.toggle('hide', mode !== 2);
}

function bindOptions(panel, entry, edited) {
    for (const field of options) {
        const name = field.charAt(0).toLowerCase() + field.slice(1);
        const input = panel.querySelector(`[data-name="${name}"]`);
        const help = input.closest('.checkboxContainer').querySelector('p');
        help.id = `pp-${field}-${entry.key}`;
        input.setAttribute('aria-describedby', help.id);
        input.checked = entry.policy[field];
        input.addEventListener('change', () => {
            entry.policy[field] = input.checked;
            edited();
        });
    }
}

function populateEditor(row, entry, context, edited) {
    const { view, strings, activity } = context;
    const panel = view.querySelector('#ppEditorTemplate').content.cloneNode(true);
    localize(panel, strings);
    const select = panel.querySelector('select');
    select.id = 'ppMode-' + entry.key;
    panel.querySelector('[data-name="modeLabel"]').htmlFor = select.id;
    const description = panel.querySelector('[data-name="modeDescription"]');
    description.id = 'ppHelp-' + entry.key;
    select.setAttribute('aria-describedby', description.id);
    select.value = String(entry.policy.Mode);
    select.querySelector('option[value="3"]').disabled = !activity;
    setMode(panel, entry, strings);
    select.addEventListener('change', () => {
        entry.policy.Mode = Number(select.value);
        setMode(row, entry, strings);
        edited();
    });
    bindOptions(panel, entry, edited);
    panel.querySelector('[data-name="missingUser"]').classList.toggle('hide', !entry.missing);
    panel.querySelector('[data-name="cleanup"]').hidden = entry.missing;
    const preview = panel.querySelector('[data-name="preview"]');
    preview.disabled = entry.missing;
    if (!entry.missing) {
        bindCleanup(panel, entry.policy, strings);
    }
    row.querySelector('details').append(panel);
}

function createUserRow(entry, context) {
    const { view, strings } = context;
    const row = view.querySelector('#privatePlaybackUserTemplate').content.firstElementChild.cloneNode(true);
    row.querySelector('[data-name="userName"]').textContent = entry.policy.LastKnownName;
    summarize(row, entry, strings);
    function edited() {
        entry.changed = entry.policy.Mode !== entry.initial.Mode
            || (entry.policy.Mode === 2 && options.some(field => entry.policy[field] !== entry.initial[field]));
        summarize(row, entry, strings);
        context.updateCount();
    }
    const editor = row.querySelector('details');
    editor.addEventListener('toggle', () => {
        if (editor.open && !row.querySelector('select')) {
            populateEditor(row, entry, context, edited);
        }
    });
    return row;
}

function createDirectory(view) {
    const query = view.querySelector('#ppQuery');
    const policy = view.querySelector('#ppPolicy');
    const accountFilter = view.querySelector('#ppAccount');
    const reset = view.querySelector('#ppReset');
    const list = view.querySelector('#privatePlaybackUsers');
    const empty = view.querySelector('#ppEmpty');
    const first = view.querySelector('#ppFirst');
    const last = view.querySelector('#ppLast');
    const previous = view.querySelector('#ppPrev');
    const next = view.querySelector('#ppNext');
    const pending = view.querySelector('#ppPendingCount');
    let page = 0;
    let context;
    let accounts = [];
    let matches = [];

    function updateCount() {
        const count = accounts.filter(entry => entry.changed).length;
        pending.textContent = count ? context.strings.PendingCount.replace('{count}', count) : '';
        pending.parentElement.classList.toggle('ppDirty', count > 0);
    }

    function displayPage(index) {
        const { strings } = context;
        const pages = Math.ceil(matches.length / pageSize);
        page = Math.max(0, Math.min(index, pages - 1));
        const start = page * pageSize;
        const visible = matches.slice(start, start + pageSize);
        list.replaceChildren(...visible.map(entry => createUserRow(entry, context)));
        empty.hidden = matches.length > 0;
        empty.textContent = accounts.length ? strings.NoMatches : strings.NoUsers;
        view.querySelector('#ppResults').textContent = strings.Results
            .replace('{count}', matches.length).replace('{total}', accounts.length);
        view.querySelector('#ppPagination').hidden = pages <= 1;
        view.querySelector('#ppPage').textContent = strings.Page.replace('{page}', page + 1).replace('{pages}', pages);
        first.disabled = page === 0;
        previous.disabled = first.disabled;
        last.disabled = page + 1 >= pages;
        next.disabled = last.disabled;
    }

    function applyFilters(index) {
        const text = searchText(query.value.trim());
        // A short name such as 'Bea' should not match unrelated GUIDs.
        const id = userKey(text);
        const searchId = /^[a-f0-9]{8,32}$/.test(id);
        const mode = policy.value;
        const type = accountFilter.value;
        reset.hidden = !query.value && !mode && !type;
        matches = accounts.filter(entry =>
            (entry.name.includes(text) || (searchId && entry.key.includes(id)))
            && (!mode || String(entry.policy.Mode) === mode)
            && (!type || entry[type]));
        displayPage(index);
    }

    function move(index) {
        displayPage(index);
        list.querySelector('summary')?.focus();
    }

    query.addEventListener('input', () => applyFilters(0));
    policy.addEventListener('change', () => applyFilters(0));
    accountFilter.addEventListener('change', () => applyFilters(0));
    first.addEventListener('click', () => move(0));
    previous.addEventListener('click', () => move(page - 1));
    next.addEventListener('click', () => move(page + 1));
    last.addEventListener('click', () => move(Math.ceil(matches.length / pageSize) - 1));
    reset.addEventListener('click', () => {
        query.value = '';
        policy.value = '';
        accountFilter.value = '';
        applyFilters(0);
        query.focus();
    });
    return {
        reset() {
            query.value = '';
            policy.value = '';
            accountFilter.value = '';
            page = 0;
            accounts = [];
            matches = [];
        },
        load(users, configuration, status, strings) {
            for (const [button, label] of [[first, strings.First], [previous, strings.Previous],
                [next, strings.Next], [last, strings.Last]]) {
                button.setAttribute('aria-label', label);
                button.title = label;
            }
            view.querySelector('#ppMigration').hidden = configuration.SchemaVersion !== 1;
            context = { view, strings, activity: status.ActivityFilterAvailable, updateCount };
            accounts = accountsFor(users, configuration, view.lang);
            if (accountFilter.value === 'changed') {
                accountFilter.value = '';
            }
            updateCount();
            applyFilters(page);
        },
        policies: () => readPolicies(accounts)
    };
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

function bindCleanup(panel, policy, strings) {
    const preview = panel.querySelector('[data-name="preview"]');
    const clear = panel.querySelector('[data-name="clear"]');
    const result = panel.querySelector('[data-name="cleanupResult"]');
    const url = `PrivatePlayback/Users/${encodeURIComponent(policy.UserId)}/PlaybackData/`;
    let reviewed = false;

    async function run(isPreview) {
        reviewed = false;
        preview.disabled = true;
        clear.disabled = true;
        clear.hidden = true;
        result.textContent = strings.Loading;
        try {
            const response = isPreview
                ? await requestJson(url + 'Preview', 'GET')
                : await requestJson(url + 'Clear', 'POST', { Confirmation: 'CLEAR_PLAYBACK_DATA' });
            const count = isPreview ? response.AffectedItemCount : response.ClearedItemCount;
            if (userKey(response.UserId) !== userKey(policy.UserId) || !Number.isSafeInteger(count) || count < 0) {
                throw new Error('Invalid cleanup result');
            }
            reviewed = isPreview && count > 0;
            clear.disabled = !reviewed;
            clear.hidden = !reviewed;
            result.textContent = (isPreview ? strings.PreviewResult : strings.ClearResult).replace('{count}', count);
        } catch {
            result.textContent = strings.CleanupError;
        } finally {
            preview.disabled = false;
        }
    }

    preview.addEventListener('click', () => run(true));
    clear.addEventListener('click', async () => {
        if (reviewed && window.confirm(policy.LastKnownName + '\n\n' + strings.ConfirmPrompt)) {
            await run(false);
        }
    });
}

function protectedFields(policy, legacy = false) {
    const mode = modeValue(policy.Mode);
    const fields = options.filter(key => mode === '1' || mode === '3' || (mode === '2' && policy[key] === false));
    if (legacy) {
        return fields.filter(key => key === 'RememberProgress');
    }
    if (mode === '3') {
        fields.push('PersonalMarks');
    }
    return fields;
}

function removalList(current, updated, strings) {
    const previous = new Map(current.UserPolicies.map(policy =>
        [userKey(policy.UserId), protectedFields(policy, current.SchemaVersion === 1)]));
    const affected = [];
    for (const policy of updated) {
        const existing = previous.get(userKey(policy.UserId)) ?? [];
        const fields = protectedFields(policy).filter(field => !existing.includes(field));
        if (fields.length) {
            const name = policy.LastKnownName || policy.UserId;
            const row = document.createElement('li');
            const accountName = document.createElement('bdi');
            accountName.textContent = name;
            row.append(accountName, ' — ' + fields.map(key => strings['Clear' + key]).join(' · '));
            affected.push(row);
        }
    }
    return affected;
}

function confirmRemoval(dialog, rows) {
    dialog.querySelector('ul').replaceChildren(...rows);
    dialog.returnValue = 'cancel';
    return new Promise(resolve => {
        dialog.addEventListener('close', () => resolve(dialog.returnValue === 'save'), { once: true });
        dialog.showModal();
    });
}

function showReportingPlugins(view, plugins) {
    const reports = view.querySelector('#privatePlaybackReports');
    reports.hidden = true;
    const list = reports.querySelector('ul');
    list.replaceChildren();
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
    const stylesheet = document.createElement('link');
    stylesheet.rel = 'stylesheet';
    stylesheet.href = ApiClient.getUrl('web/ConfigurationPage', { name: 'PrivatePlayback.config.css' });
    view.prepend(stylesheet);
    const directory = createDirectory(view);
    const section = view.querySelector('#ppDirectory');
    const review = view.querySelector('#ppReview');
    const shield = view.querySelector('.verified_user');
    const form = view.querySelector('#privatePlaybackConfigurationForm');
    const save = form.querySelector('button[type="submit"]');
    const message = view.querySelector('#privatePlaybackStatus');
    const reason = view.querySelector('#privatePlaybackStatusReason');
    let strings;
    let original;
    let generation = 0;

    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (save.disabled) {
            return;
        }
        const revision = generation;
        save.disabled = true;
        section.inert = true;
        try {
            const updated = directory.policies();
            const rows = removalList(JSON.parse(original), updated, strings);
            if (rows.length && !await confirmRemoval(review, rows)) {
                save.disabled = false;
                return;
            }

            // Re-read after the review in case another administrator changed a policy.
            Dashboard.showLoadingMsg();
            const current = await ApiClient.getPluginConfiguration(pluginId);
            if (revision !== generation) {
                return;
            }
            if (JSON.stringify(current) !== original) {
                Dashboard.alert(strings.ChangedElsewhere);
                return;
            }
            current.SchemaVersion = 2;
            current.UserPolicies = updated;
            const result = await ApiClient.updatePluginConfiguration(pluginId, current);
            if (revision === generation) {
                Dashboard.processPluginConfigurationUpdateResult(result);
                await refresh();
            }
        } catch {
            if (revision === generation) {
                Dashboard.alert(strings.SaveError);
                save.disabled = false;
            }
        } finally {
            section.inert = false;
            Dashboard.hideLoadingMsg();
        }
    });

    async function refresh() {
        const revision = ++generation;
        view.querySelector('#privatePlaybackPending').hidden = true;
        view.querySelector('#privatePlaybackReports').hidden = true;
        save.disabled = true;
        section.hidden = true;
        shield.hidden = true;
        message.textContent = '';
        reason.textContent = '';
        view.querySelector('#privatePlaybackUsers').replaceChildren();
        Dashboard.showLoadingMsg();
        try {
            const culture = selectCulture();
            const translations = await loadStrings();
            if (revision !== generation) {
                return;
            }
            strings = translations;
            const [configuration, users, status, plugins] = await Promise.all([
                ApiClient.getPluginConfiguration(pluginId),
                ApiClient.getUsers(),
                requestJson('PrivatePlayback/Status', 'GET'),
                ApiClient.getInstalledPlugins().catch(() => [])
            ]);
            if (revision !== generation) {
                return;
            }
            view.lang = culture;
            view.dir = ['ar-SA', 'ur-PK'].includes(culture) ? 'rtl' : 'ltr';
            localize(view, strings);
            showReportingPlugins(view, plugins);
            view.querySelector('#privatePlaybackPending').hidden = !status.CleanupPending;
            const detail = status.IsActive && status.ActivityFilterAvailable ? '' : status.Reason;
            reason.textContent = [detail, strings.ServerVersion, status.ServerVersion].join(' ').trim();
            message.textContent = status.IsActive ? strings.EnforcementActive : strings.EnforcementInactive;
            if (![1, 2].includes(configuration.SchemaVersion) || !status.IsActive) {
                return;
            }
            directory.load(users, configuration, status, strings);
            section.hidden = false;
            shield.hidden = false;
            original = JSON.stringify(configuration);
            save.disabled = false;
        } catch {
            if (revision === generation) {
                message.textContent = strings?.LoadError || 'Unable to load Private Playback.';
            }
        } finally {
            Dashboard.hideLoadingMsg();
        }
    }

    view.addEventListener('viewhide', () => {
        generation++;
        if (review.open) {
            review.close('cancel');
        }
    });

    view.addEventListener('viewshow', async () => {
        directory.reset();
        await refresh();
    });
}
