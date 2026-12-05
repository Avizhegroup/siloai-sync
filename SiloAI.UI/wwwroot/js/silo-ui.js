// Small UI helpers for Blazor pages. Exposed as window.siloUi.
window.siloUi = (() => {
    return {
        // Brings an element into view (used when "Edit" fills a form that sits above a long list).
        scrollToId: (id) => {
            const element = document.getElementById(id);
            if (element) {
                element.scrollIntoView({ behavior: 'smooth', block: 'start' });
            }
        }
    };
})();
