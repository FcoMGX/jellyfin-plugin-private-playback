(() => {
    'use strict';
    const style = document.createElement('style');
    style.textContent = `
        button[is="emby-playstatebutton"], button.btnPlaystate, button[data-method="markPlayed"],
        button.actionSheetMenuItem:is([data-id="markplayed"], [data-id="markunplayed"]) {
            display: none !important;
        }
        :is(.cardOverlayButton-br, .listViewUserDataButtons) button[data-action="none"]:has(svg[data-testid="CheckIcon"], svg path[d^="M9 16.17 "]) {
            display: none !important;
        }
    `;

    let account;
    let generation = 0;
    let timer;

    function applyVisibility(hide) {
        if (hide === true) {
            document.head.append(style);
        } else {
            style.remove();
        }
    }

    async function refresh() {
        const version = ++generation;
        const client = globalThis.ApiClient;
        const current = client?.getCurrentUserId?.();
        if (account !== current) {
            style.remove();
            account = current;
        }
        if (!current) {
            return;
        }

        try {
            const url = new URL(client.getUrl('PrivatePlayback/Me/HideWatched'), document.baseURI);
            if (url.origin !== location.origin) {
                style.remove();
                return;
            }
            const hide = await client.ajax({ url: url.href, type: 'GET', dataType: 'json' });
            if (version === generation && current === globalThis.ApiClient?.getCurrentUserId?.()) {
                applyVisibility(hide);
            }
        } catch {
            if (version === generation) {
                style.remove();
            }
        }
    }

    function schedule() {
        clearTimeout(timer);
        timer = setTimeout(refresh, 100);
    }

    document.addEventListener('viewshow', schedule, true);
    for (const event of ['pageshow', 'focus', 'hashchange']) {
        globalThis.addEventListener(event, schedule);
    }
    schedule();
})();
