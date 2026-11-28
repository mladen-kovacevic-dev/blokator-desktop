const redirectRules = [
  {
    host: /(^|\.)youtube\.com$/i,
    test: (path) => path === "/shorts" || path.startsWith("/shorts/"),
    target: "https://www.youtube.com/"
  },
  {
    host: /(^|\.)instagram\.com$/i,
    test: (path) =>
      path === "/reel" ||
      path.startsWith("/reel/") ||
      path === "/reels" ||
      path.startsWith("/reels/") ||
      path === "/explore" ||
      path.startsWith("/explore/"),
    target: "https://www.instagram.com/"
  },
  {
    host: /(^|\.)tiktok\.com$/i,
    test: (path) =>
      path === "/foryou" ||
      path.startsWith("/foryou/") ||
      path === "/following" ||
      path.startsWith("/following/") ||
      /^\/@[^/]+\/video\//i.test(path),
    target: "https://www.tiktok.com/"
  }
];

const adResourceTypes = [
  "main_frame",
  "sub_frame",
  "stylesheet",
  "script",
  "image",
  "font",
  "object",
  "xmlhttprequest",
  "ping",
  "csp_report",
  "media",
  "websocket",
  "other"
];

const adUrlFilters = [
  "||doubleclick.net^",
  "||googlesyndication.com^",
  "||googleadservices.com^",
  "||googletagservices.com^",
  "||adservice.google.com^",
  "||pagead2.googlesyndication.com^",
  "||securepubads.g.doubleclick.net^",
  "||pubads.g.doubleclick.net^",
  "||2mdn.net^",
  "||imasdk.googleapis.com^",
  "||ads.youtube.com^",
  "||ads.tiktok.com^",
  "||ads-api.tiktok.com^",
  "||analytics.tiktok.com^",
  "||facebook.com/tr^",
  "||connect.facebook.net^",
  "||ads.facebook.com^",
  "||google-analytics.com^",
  "||analytics.google.com^",
  "||googletagmanager.com^",
  "||hotjar.com^",
  "||hotjar.io^",
  "||scorecardresearch.com^",
  "||quantserve.com^",
  "||taboola.com^",
  "||outbrain.com^",
  "||criteo.com^",
  "||criteo.net^",
  "||adnxs.com^",
  "||rubiconproject.com^",
  "||openx.net^",
  "||pubmatic.com^",
  "||smartadserver.com^",
  "||yieldmo.com^",
  "||adform.net^",
  "||bidswitch.net^",
  "||lijit.com^",
  "||casalemedia.com^",
  "||media.net^",
  "||zedo.com^",
  "||exoclick.com^",
  "||juicyads.com^",
  "||trafficjunky.net^",
  "||adsterra.com^",
  "||popads.net^",
  "||propellerads.com^",
  "||mgid.com^",
  "||revcontent.com^",
  "||adroll.com^",
  "||adsrvr.org^",
  "||moatads.com^",
  "||rlcdn.com^",
  "||smaato.net^",
  "||inmobi.com^",
  "||unityads.unity3d.com^"
  ,"||amazon-adsystem.com^",
  "||aaxads.com^",
  "||adsafeprotected.com^",
  "||ads-twitter.com^",
  "||ads.linkedin.com^",
  "||bat.bing.com^",
  "||bing.com/fd/ls^",
  "||clarity.ms^",
  "||segment.io^",
  "||segment.com^",
  "||mixpanel.com^",
  "||amplitude.com^",
  "||branch.io^",
  "||appsflyer.com^",
  "||adjust.com^",
  "||kochava.com^",
  "||impactradius-event.com^",
  "||sharethrough.com^",
  "||undertone.com^",
  "||adition.com^",
  "||adscale.de^",
  "||adspirit.de^",
  "||adtech.de^",
  "||adtechus.com^",
  "||advertising.com^",
  "||aolcdn.com/ads^",
  "||bluekai.com^",
  "||demdex.net^",
  "||everesttech.net^",
  "||mathtag.com^",
  "||mookie1.com^",
  "||rfihub.com^",
  "||serving-sys.com^",
  "||sizmek.com^",
  "||spotxchange.com^",
  "||springserve.com^",
  "||teads.tv^",
  "||tremorhub.com^",
  "||vidoomy.com^",
  "||yandex.ru/ads^",
  "||yandexadexchange.net^",
  "||adfox.ru^",
  "||rambler.ru/advert^",
  "||gemius.pl^",
  "||gemius.com^",
  "||chartbeat.com^",
  "||skimresources.com^",
  "||skimlinks.com^",
  "||linksynergy.com^",
  "||awin1.com^",
  "||dwin1.com^",
  "||partnerize.com^",
  "||tiktok.com/i18n/pixel^",
  "||analytics.twitter.com^",
  "||snap.licdn.com^",
  "||px.ads.linkedin.com^",
  "||static.ads-twitter.com^",
  "||tr.snapchat.com^",
  "||sc-static.net/scevent.min.js^",
  "||pinterest.com/ct^",
  "||ct.pinterest.com^",
  "||redditstatic.com/ads^",
  "||alb.reddit.com^",
  "||events.reddit.com^"
];

const adRegexFilters = [
  String.raw`[?&](adid|ad_id|adunit|ad_unit|adslot|ad_slot|adgroup|ad_group|adserver|adserverid|advertiser|campaignid|utm_ad)=`,
  String.raw`\/(pagead|pubads|gampad|securepubads|adserver|adservice|adservices|adsystem|ads?)\/`,
  String.raw`\/(prebid|vast|vpaid|ima3|adsbygoogle|googletagservices|pubads_impl)[^\/]*\.(js|mjs|php|json|xml)`,
  String.raw`(^|[\/_.-])(banner|sponsor|sponsored|promoted|advertisement)([\/_.-]|$)`,
  String.raw`(doubleclick|googlesyndication|googleadservices|adservice)\.`
];

const urlRules = adUrlFilters.map((urlFilter, index) => ({
  id: 10000 + index,
  priority: 1,
  action: { type: "block" },
  condition: {
    urlFilter,
    resourceTypes: adResourceTypes
  }
}));

const regexRules = adRegexFilters.map((regexFilter, index) => ({
  id: 11000 + index,
  priority: 1,
  action: { type: "block" },
  condition: {
    regexFilter,
    resourceTypes: [
      "sub_frame",
      "script",
      "image",
      "xmlhttprequest",
      "ping",
      "media",
      "websocket",
      "other"
    ]
  }
}));

const adRules = [...urlRules, ...regexRules];

let settings = {
  reelsRedirectEnabled: true,
  adBlockEnabled: false
};

function readManagedSettings() {
  chrome.storage.managed.get(
    {
      reelsRedirectEnabled: true,
      adBlockEnabled: false
    },
    (items) => {
      if (chrome.runtime.lastError) {
        applyAdBlockRules(false);
        return;
      }

      settings.reelsRedirectEnabled = items.reelsRedirectEnabled !== false;
      settings.adBlockEnabled = items.adBlockEnabled === true;
      applyAdBlockRules(settings.adBlockEnabled);
    }
  );
}

function applyAdBlockRules(enabled) {
  chrome.declarativeNetRequest.updateDynamicRules(
    {
      removeRuleIds: adRules.map((rule) => rule.id),
      addRules: enabled ? adRules : []
    },
    () => {
    }
  );
}

function redirectTarget(rawUrl) {
  if (!settings.reelsRedirectEnabled) {
    return null;
  }

  let url;
  try {
    url = new URL(rawUrl);
  } catch {
    return null;
  }

  for (const rule of redirectRules) {
    if (rule.host.test(url.hostname) && rule.test(url.pathname)) {
      return rule.target;
    }
  }

  return null;
}

function guard(details) {
  if (details.frameId !== 0 || details.tabId < 0) {
    return;
  }

  const target = redirectTarget(details.url);
  if (!target || details.url === target) {
    return;
  }

  chrome.tabs.update(details.tabId, { url: target });
}

readManagedSettings();
chrome.storage.onChanged.addListener((changes, area) => {
  if (area !== "managed") {
    return;
  }

  if (changes.reelsRedirectEnabled) {
    settings.reelsRedirectEnabled = changes.reelsRedirectEnabled.newValue !== false;
  }
  if (changes.adBlockEnabled) {
    settings.adBlockEnabled = changes.adBlockEnabled.newValue === true;
    applyAdBlockRules(settings.adBlockEnabled);
  }
});

chrome.webNavigation.onCommitted.addListener(guard);
chrome.webNavigation.onHistoryStateUpdated.addListener(guard);
chrome.webNavigation.onReferenceFragmentUpdated.addListener(guard);
