(() => {
    'use strict';
    const style = document.createElement('style');
    const watched = `
        button[is="emby-playstatebutton"], button.btnPlaystate, button[data-method="markPlayed"],
        button.actionSheetMenuItem:is([data-id="markplayed"], [data-id="markunplayed"]) {
            display: none !important;
        }
        :is(.cardOverlayButton-br, .listViewUserDataButtons) button[data-action="none"]:has(svg[data-testid="CheckIcon"], svg path[d^="M9 16.17 "]) {
            display: none !important;
        }
    `;

    // Home rows are reorderable. Jellyfin 12.4 distinguishes Next Up from
    // Resume using the header wrapper, and identifies the media by its monitor.
    const nextUp = `
        #nextUpItemsSection, .noNextUpItems, .nextUpSection,
        .homeSectionsContainer > .verticalSection:has(> .sectionTitleContainer):has(.itemsContainer[data-monitor="videoplayback,markplayed"]) {
            display: none !important;
        }
    `;
    const resume = `
        #resumableSection,
        .homeSectionsContainer > .verticalSection:has(> h2.sectionTitle):has(.itemsContainer:is([data-monitor="videoplayback,markplayed"], [data-monitor="audioplayback,markplayed"], [data-monitor="markplayed"])) {
            display: none !important;
        }
    `;

    const historyRows = `
        #musicRecommendedPage #recentlyPlayed, #musicRecommendedPage #topPlayed {
            display: none !important;
        }
    `;

    let account;
    let generation = 0;
    let timer;

    function applyVisibility(controls) {
        const rules = (controls?.HideWatched === true ? watched + nextUp : '')
            + (controls?.HideResume === true ? resume : '')
            + (controls?.HideHistory === true ? historyRows : '');
        if (!rules) {
            style.remove();
            return;
        }
        style.textContent = rules;
        document.head.append(style);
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
            const url = new URL(client.getUrl('PrivatePlayback/Me/Controls'), document.baseURI);
            if (url.origin !== location.origin) {
                style.remove();
                return;
            }
            const controls = await client.ajax({ url: url.href, type: 'GET', dataType: 'json' });
            if (version === generation && current === globalThis.ApiClient?.getCurrentUserId?.()) {
                applyVisibility(controls);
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
