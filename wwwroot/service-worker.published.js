// Safari-safe offline Service Worker for PrevoyanceCH (.NET 10 Blazor WASM PWA)
self.importScripts('./service-worker-assets.js');
self.addEventListener('install', function (event) { event.waitUntil(onInstall(event)); });
self.addEventListener('activate', function (event) { event.waitUntil(onActivate(event)); });
self.addEventListener('fetch', function (event) { event.respondWith(onFetch(event)); });

var cacheNamePrefix = 'prevoyancech-cache-v1-';
var cacheName = cacheNamePrefix + self.assetsManifest.version;
var offlineAssetsInclude = [
    /\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.mjs$/, /\.js$/, /\.json$/,
    /\.css$/, /\.woff2?$/, /\.png$/, /\.jpe?g$/, /\.gif$/, /\.ico$/,
    /\.svg$/, /\.blat$/, /\.dat$/, /\.webmanifest$/
];
var offlineAssetsExclude = [/^service-worker\.js$/];

var base = new URL('./', self.location.href).pathname;
var baseUrl = new URL(base, self.origin);
var manifestUrlList = self.assetsManifest.assets.map(function (asset) {
    return new URL(asset.url, baseUrl).href;
});

async function onInstall() {
    var cache = await caches.open(cacheName);
    var assetsToCache = self.assetsManifest.assets
        .filter(function (asset) {
            return offlineAssetsInclude.some(function (pattern) { return pattern.test(asset.url); });
        })
        .filter(function (asset) {
            return !offlineAssetsExclude.some(function (pattern) { return pattern.test(asset.url); });
        });

    await Promise.allSettled(
        assetsToCache.map(async function (asset) {
            try {
                var req = new Request(asset.url, { cache: 'no-cache' });
                var resp = await fetch(req);
                if (resp.ok) {
                    await cache.put(req, resp);
                }
            } catch (e) { }
        })
    );

    await self.skipWaiting();
}

async function onActivate() {
    var cacheKeys = await caches.keys();
    await Promise.all(cacheKeys
        .filter(function (key) { return key.indexOf(cacheNamePrefix) === 0 && key !== cacheName; })
        .map(function (key) { return caches.delete(key); }));
    await self.clients.claim();
}

async function onFetch(event) {
    if (event.request.method !== 'GET') {
        return fetch(event.request);
    }

    var shouldServeIndexHtml = event.request.mode === 'navigate'
        && !manifestUrlList.some(function (url) { return url === event.request.url; });

    if (shouldServeIndexHtml) {
        var cache = await caches.open(cacheName);
        try {
            var networkResp = await fetch(new Request('index.html', { cache: 'no-cache' }));
            if (networkResp && networkResp.ok) {
                cache.put('index.html', networkResp.clone()).catch(function () { });
                return networkResp;
            }
        } catch (e) { }
        var cachedIndex = await cache.match('index.html');
        if (cachedIndex) return cachedIndex;
        return fetch(event.request);
    }

    var cacheStatic = await caches.open(cacheName);
    try {
        var netResp = await fetch(event.request);
        if (netResp && netResp.ok && event.request.url.indexOf(self.origin) === 0) {
            cacheStatic.put(event.request, netResp.clone()).catch(function () { });
        }
        return netResp;
    } catch (e) {
        var cachedResponse = await cacheStatic.match(event.request);
        if (cachedResponse) return cachedResponse;
        throw e;
    }
}
