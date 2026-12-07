// In development the worker always fetches from the network, so a change shows on the next load.
// Publish replaces this file with service-worker.published.js.
self.addEventListener('fetch', () => { });
