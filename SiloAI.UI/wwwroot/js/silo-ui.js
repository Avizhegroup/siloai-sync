// Small UI helpers for Blazor pages. Exposed as window.siloUi.
window.siloUi = (() => {
    return {
        // Brings an element into view (used when "Edit" fills a form that sits above a long list).
        scrollToId: (id) => {
            const element = document.getElementById(id);
            if (element) {
                element.scrollIntoView({ behavior: 'smooth', block: 'start' });
            }
        },

        // Plays a video that arrives as a stream (the API needs the admin's token, so the browser
        // cannot simply open its URL): the bytes become a blob that the <video> element plays.
        playVideo: async (elementId, streamRef, contentType) => {
            const element = document.getElementById(elementId);
            if (!element) {
                return;
            }

            const buffer = await streamRef.arrayBuffer();
            const blob = new Blob([buffer], { type: contentType || 'video/mp4' });

            if (element.dataset.objectUrl) {
                URL.revokeObjectURL(element.dataset.objectUrl);
            }

            const url = URL.createObjectURL(blob);
            element.dataset.objectUrl = url;
            element.src = url;
            element.load();
        },

        // Stops and clears the player (the video was deleted).
        clearVideo: (elementId) => {
            const element = document.getElementById(elementId);
            if (!element) {
                return;
            }

            element.pause();

            if (element.dataset.objectUrl) {
                URL.revokeObjectURL(element.dataset.objectUrl);
                delete element.dataset.objectUrl;
            }

            element.removeAttribute('src');
            element.load();
        },

        // Saves a streamed file with the browser's normal download.
        downloadFile: async (fileName, streamRef, contentType) => {
            const buffer = await streamRef.arrayBuffer();
            const blob = new Blob([buffer], { type: contentType || 'application/octet-stream' });
            const url = URL.createObjectURL(blob);
            const anchor = document.createElement('a');

            anchor.href = url;
            anchor.download = fileName;
            document.body.appendChild(anchor);
            anchor.click();
            anchor.remove();

            setTimeout(() => URL.revokeObjectURL(url), 10000);
        }
    };
})();
