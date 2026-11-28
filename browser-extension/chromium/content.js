(function () {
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

  const highRisk = [
    /\bxxx\b/i,
    /\bnsfw\b/i,
    /\bporn/i,
    /\bsex\b/i,
    /\bnude\b/i,
    /\bnaked\b/i,
    /\berotic/i,
    /\bhentai\b/i,
    /\bonlyfans\b/i,
    /\btopless\b/i,
    /\blingerie\b/i,
    /\bcleavage\b/i,
    /\bboobs?\b/i,
    /\bbreasts?\b/i,
    /\bass\b/i,
    /\bbooty\b/i,
    /\btwerk/i,
    /\bbrus\b/i,
    /\bzadnjic/i,
    /\bguzic/i,
    /\bdupe\b/i,
    /\bgola?\b/i,
    /\bgolo\b/i,
    /\bseksi\b/i,
    /\berotsk/i,
    /\bporno\b/i
  ];

  const mediumRisk = [
    /\bbikini\b/i,
    /\bswimsuit\b/i,
    /\bunderwear\b/i,
    /\bmodel\b/i,
    /\bhot\b/i,
    /\b18\+\b/i,
    /\badult\b/i,
    /\bthirst\b/i,
    /\bseductive\b/i,
    /\bprovocative\b/i,
    /\bgrudi\b/i,
    /\bkupa(ci|cih|ci)\b/i
  ];

  let settings = {
    reelsRedirectEnabled: true,
    blackFilterEnabled: false,
    blackFilterMode: "normal",
    adBlockEnabled: false
  };
  let lastRedirectAt = 0;
  let scanTimer = 0;
  let youtubeAdCover = null;
  let lastCleanYouTubeTime = 0;
  let lastYouTubeAdReloadAt = 0;
  let lastYouTubeAdSeenAt = 0;
  let youtubeAdStartedAt = 0;
  let lastYouTubeSkipClickAt = 0;

  injectStyle();
  readManagedSettings();

  function readManagedSettings() {
    if (!chrome?.storage?.managed) {
      startGuards();
      return;
    }

    chrome.storage.managed.get(
      {
        reelsRedirectEnabled: true,
        blackFilterEnabled: false,
        blackFilterMode: "normal",
        adBlockEnabled: false
      },
      (items) => {
        if (!chrome.runtime.lastError) {
          settings.reelsRedirectEnabled = items.reelsRedirectEnabled !== false;
          settings.blackFilterEnabled = items.blackFilterEnabled === true;
          settings.blackFilterMode = items.blackFilterMode === "strict" ? "strict" : "normal";
          settings.adBlockEnabled = items.adBlockEnabled === true;
        }

        startGuards();
      }
    );

    chrome.storage.onChanged.addListener((changes, area) => {
      if (area !== "managed") {
        return;
      }

      if (changes.reelsRedirectEnabled) {
        settings.reelsRedirectEnabled = changes.reelsRedirectEnabled.newValue !== false;
      }
      if (changes.blackFilterEnabled) {
        settings.blackFilterEnabled = changes.blackFilterEnabled.newValue === true;
      }
      if (changes.blackFilterMode) {
        settings.blackFilterMode = changes.blackFilterMode.newValue === "strict" ? "strict" : "normal";
      }
      if (changes.adBlockEnabled) {
        settings.adBlockEnabled = changes.adBlockEnabled.newValue === true;
      }

      scanAdFilter();
      scanBlackFilter();
      redirectIfNeeded();
    });
  }

  function startGuards() {
    wrapHistory("pushState");
    wrapHistory("replaceState");
    addEventListener("popstate", onNavigationSignal, true);
    addEventListener("hashchange", onNavigationSignal, true);
    addEventListener("scroll", scheduleScan, { passive: true });
    addEventListener("resize", scheduleScan, { passive: true });

    new MutationObserver(onNavigationSignal).observe(document.documentElement, {
      childList: true,
      subtree: true,
      attributes: true,
      attributeFilter: ["src", "alt", "title", "aria-label", "class", "style"]
    });

    redirectIfNeeded();
    scanAdFilter();
    scanBlackFilter();
    setInterval(redirectIfNeeded, 500);
    setInterval(skipYouTubeAds, 80);
    setInterval(scanAdFilter, 900);
    setInterval(scanBlackFilter, 1200);
  }

  function getRedirectTarget() {
    if (!settings.reelsRedirectEnabled) {
      return null;
    }

    for (const rule of redirectRules) {
      if (rule.host.test(location.hostname) && rule.test(location.pathname)) {
        return rule.target;
      }
    }

    return null;
  }

  function redirectIfNeeded() {
    const target = getRedirectTarget();
    if (!target || location.href === target) {
      return;
    }

    const now = Date.now();
    if (now - lastRedirectAt < 350) {
      return;
    }

    lastRedirectAt = now;
    location.replace(target);
  }

  function wrapHistory(methodName) {
    const original = history[methodName];
    if (original.__blokatorWrapped) {
      return;
    }

    history[methodName] = function () {
      const result = original.apply(this, arguments);
      setTimeout(onNavigationSignal, 0);
      return result;
    };
    history[methodName].__blokatorWrapped = true;
  }

  function onNavigationSignal() {
    redirectIfNeeded();
    scheduleScan();
  }

  function scheduleScan() {
    clearTimeout(scanTimer);
    scanTimer = setTimeout(() => {
      scanAdFilter();
      scanBlackFilter();
    }, 120);
  }

  function scanAdFilter() {
    const hidden = document.querySelectorAll(".blokator-ad-hidden");
    if (!settings.adBlockEnabled) {
      hidden.forEach((element) => element.classList.remove("blokator-ad-hidden"));
      return;
    }

    const selectors = [
      "iframe[src*='doubleclick']",
      "iframe[src*='googlesyndication']",
      "iframe[src*='adservice']",
      "iframe[id*='ad']",
      "iframe[name*='ad']",
      "ins.adsbygoogle",
      "[data-ad-client]",
      "[data-ad-slot]",
      "[data-ad-format]",
      "[data-ad-status]",
      "[data-google-query-id]",
      "[data-testid*='sponsor']",
      "[id^='google_ads']",
      "[id*='google_ads']",
      "[id*='doubleclick']",
      "[id^='ad-']",
      "[id$='-ad']",
      "[id*='-ad-']",
      "[id*='_ad_']",
      "[class~='ad']",
      "[class*=' ad-']",
      "[class*='-ad ']",
      "[class*='-ad-']",
      "[class*='_ad_']",
      "[class*='adsbygoogle']",
      "[class*='ad-container']",
      "[class*='ad_container']",
      "[class*='ad-wrapper']",
      "[class*='ad_wrapper']",
      "[class*='ad-banner']",
      "[class*='ad_banner']",
      "[class*='ad-slot']",
      "[class*='ad_slot']",
      "[class*='advertisement']",
      "[class*='advertorial']",
      "[class*='sponsored']",
      "[class*='sponsor']",
      "[class*='promoted']",
      "[aria-label*='Sponsored']",
      "[aria-label*='Advertisement']",
      "[data-testid='ad']",
      "[data-testid*='ad-']",
      "[data-testid*='ad_']",
      "#tads",
      "#tadsb",
      "div[data-text-ad]",
      "ytd-ad-slot-renderer",
      "ytd-in-feed-ad-layout-renderer",
      "ytd-promoted-sparkles-web-renderer",
      "ytd-promoted-video-renderer",
      "ytd-statement-banner-renderer",
      "ytd-companion-slot-renderer",
      "ytd-display-ad-renderer",
      "ytd-player-legacy-desktop-watch-ads-renderer",
      "ytd-action-companion-ad-renderer",
      "ytd-engagement-panel-section-list-renderer[target-id='engagement-panel-ads']",
      "ytd-rich-section-renderer:has(ytd-ad-slot-renderer)",
      "ytd-reel-shelf-renderer:has(ytd-ad-slot-renderer)",
      ".ytp-ad-module",
      ".ytp-ad-player-overlay",
      ".ytp-ad-overlay-container",
      ".ytp-ad-text-overlay",
      ".ytp-ad-image-overlay",
      ".ytp-ad-survey",
      ".ytp-ad-progress-list",
      ".ytp-ad-preview-container",
      ".ytp-ad-message-container"
    ];

    document.querySelectorAll(selectors.join(",")).forEach(hideAdElement);
    skipYouTubeAds();

    document.querySelectorAll("article, aside, div, section, li").forEach((element) => {
      if (!isVisibleBox(element)) {
        return;
      }

      const text = [
        element.id,
        element.className,
        element.getAttribute("aria-label"),
        element.getAttribute("data-testid"),
        element.textContent?.slice(0, 350)
      ].filter(Boolean).join(" ");

      if (looksLikeAdContainer(text)) {
        hideAdElement(element);
      }
    });
  }

  function looksLikeAdContainer(text) {
    return /\b(sponsored|sponsor|advertisement|advertorial|promoted|adsbygoogle|google_ads|doubleclick|ad-container|ad_container|ad-wrapper|ad-slot)\b/i.test(text) ||
      /\b(reklama|sponzorisano|sponzorirano|oglas|promovisano)\b/i.test(text);
  }

  function isVisibleBox(element) {
    const rect = element.getBoundingClientRect();
    if (rect.width < 80 || rect.height < 40) {
      return false;
    }
    if (rect.height > innerHeight * 0.8 && rect.width > innerWidth * 0.8) {
      return false;
    }

    const style = getComputedStyle(element);
    return style.display !== "none" && style.visibility !== "hidden" && Number(style.opacity || "1") > 0.05;
  }

  function hideAdElement(element) {
    if (element.closest("html, body") === element) {
      return;
    }

    element.classList.add("blokator-ad-hidden");
  }

  function skipYouTubeAds() {
    if (!settings.adBlockEnabled || !/(^|\.)youtube\.com$/i.test(location.hostname)) {
      return;
    }

    const clickedSkip = clickYouTubeSkipButtons();

    const adShowing = isYouTubeAdShowing();
    if (!adShowing) {
      youtubeAdStartedAt = 0;
      rememberYouTubePlayback();
      if (Date.now() - lastYouTubeAdSeenAt > 900) {
        removeYouTubeAdCover();
        clearYouTubeVideoBlackout();
      }
      return;
    }

    const now = Date.now();
    lastYouTubeAdSeenAt = now;
    if (!youtubeAdStartedAt) {
      youtubeAdStartedAt = now;
    }

    showYouTubeAdCover();
    applyYouTubeVideoBlackout();
    forceFinishYouTubeAdVideo();
    if (!clickedSkip && now - youtubeAdStartedAt > 650 && tryYouTubeAdReloadBypass()) {
      return;
    }

    document.querySelectorAll(".ytp-ad-module, .ytp-ad-overlay-container, .ytp-ad-player-overlay, .ytp-ad-text-overlay, .ytp-ad-image-overlay, .ytp-ad-preview-container, .ytp-ad-message-container, .ytp-ad-survey, .ytp-ad-progress-list")
      .forEach(hideAdElement);

    forceFinishYouTubeAdVideo();
  }

  function forceFinishYouTubeAdVideo() {
    const video = document.querySelector(".html5-video-player video, video.html5-main-video, video");
    if (!video || !Number.isFinite(video.duration) || video.duration <= 0 || video.duration > 1800) {
      return;
    }

    try {
      video.muted = true;
      video.playbackRate = 16;
      if (video.duration - video.currentTime > 0.25) {
        video.currentTime = Math.max(video.duration - 0.02, video.currentTime);
      }
    } catch {
    }
  }

  function clickYouTubeSkipButtons() {
    const now = Date.now();
    if (now - lastYouTubeSkipClickAt < 120) {
      return false;
    }

    const skipSelectors = [
      ".ytp-ad-skip-button",
      ".ytp-ad-skip-button-modern",
      ".ytp-skip-ad-button",
      ".ytp-skip-ad-button__button",
      ".ytp-ad-skip-button-container button",
      ".ytp-ad-skip-button-slot button",
      ".ytp-ad-skip-button-text",
      ".ytp-ad-preview-container button",
      ".ytp-ad-preview-container [role='button']",
      "button[class*='ytp-ad-skip']",
      "button[class*='skip']",
      "[role='button'][class*='skip']",
      "button[aria-label*='Skip']",
      "button[aria-label*='skip']",
      "button[aria-label*='Presko']",
      "button[aria-label*='presko']",
      "button[title*='Skip']",
      "button[title*='skip']",
      "button[title*='Presko']",
      "button[title*='presko']"
    ];

    const candidates = new Set();
    safeQueryAll(skipSelectors.join(",")).forEach((element) => candidates.add(element));
    safeQueryAll(".html5-video-player button, .html5-video-player [role='button'], ytd-player button, ytd-player [role='button']")
      .forEach((element) => candidates.add(element));

    for (const element of candidates) {
      if (clickIfSkipButton(element)) {
        lastYouTubeSkipClickAt = now;
        return true;
      }
    }

    return false;
  }

  function clickIfSkipButton(button) {
    const label = [
      button.textContent,
      button.getAttribute("aria-label"),
      button.getAttribute("title"),
      button.className
    ].filter(Boolean).join(" ");

    if (!looksLikeSkipButton(label) || !isClickableButton(button)) {
      return false;
    }

    try {
      button.dispatchEvent(new MouseEvent("mouseover", { bubbles: true, cancelable: true, view: window }));
      button.dispatchEvent(new MouseEvent("mousedown", { bubbles: true, cancelable: true, view: window }));
      button.dispatchEvent(new MouseEvent("mouseup", { bubbles: true, cancelable: true, view: window }));
      button.click();
      return true;
    } catch {
      return false;
    }
  }

  function looksLikeSkipButton(label) {
    const text = String(label || "")
      .normalize("NFD")
      .replace(/[\u0300-\u036f]/g, "")
      .replace(/\s+/g, " ")
      .trim()
      .toLowerCase();

    return /\b(skip|skip ad|skip ads|presko|preskoci|preskoci oglas|preskoci reklamu)\b/i.test(text);
  }

  function safeQueryAll(selector) {
    try {
      return Array.from(document.querySelectorAll(selector));
    } catch {
      return [];
    }
  }

  function isYouTubeAdShowing() {
    const player = document.querySelector(".html5-video-player");
    if (!player) {
      return false;
    }

    if (player.classList.contains("ad-showing") || player.classList.contains("ad-interrupting") || player.classList.contains("ad-created")) {
      return true;
    }

    if (player.querySelector(".video-ads .ad-showing, .video-ads .ytp-ad-player-overlay, .ytp-ad-player-overlay, .ytp-ad-module:not(:empty), .ytp-ad-overlay-container, .ytp-ad-text-overlay, .ytp-ad-image-overlay, .ytp-ad-preview-container, .ytp-ad-message-container, .ytp-ad-progress-list, .ytp-ad-simple-ad-badge, .ytp-ad-player-overlay-layout, .ytp-ad-duration-remaining, .ytp-ad-preview-text, .ytp-ad-badge, .ytp-ad-skip-button-container, .ytp-ad-skip-button-slot")) {
      return true;
    }

    if (document.querySelector("ytd-player-legacy-desktop-watch-ads-renderer, ytd-ad-slot-renderer, ytd-companion-slot-renderer, ytd-action-companion-ad-renderer, #player-ads:not(:empty)")) {
      return true;
    }

    const playerText = (player.textContent || "").slice(0, 3500);
    return /(sponsored|advertisement|ad [0-9]|ad \u00b7|ad will|video will play|sponzorisano|sponzorirano|oglas|reklama|presko|preskoči)/i.test(playerText);
  }

  function showYouTubeAdCover() {
    const player = document.querySelector(".html5-video-player");
    if (!player) {
      return;
    }

    if (!youtubeAdCover || !youtubeAdCover.isConnected) {
      youtubeAdCover = document.createElement("div");
      youtubeAdCover.className = "blokator-youtube-ad-cover";
      youtubeAdCover.textContent = "Blokator preskace reklamu...";
      player.appendChild(youtubeAdCover);
    }

    player.classList.add("blokator-youtube-ad-player");
  }

  function removeYouTubeAdCover() {
    if (youtubeAdCover?.isConnected) {
      youtubeAdCover.remove();
    }
    youtubeAdCover = null;
    document.querySelectorAll(".blokator-youtube-ad-player")
      .forEach((player) => player.classList.remove("blokator-youtube-ad-player"));
  }

  function rememberYouTubePlayback() {
    if (location.pathname !== "/watch") {
      return;
    }

    const video = document.querySelector("video");
    if (!video || !Number.isFinite(video.currentTime) || !Number.isFinite(video.duration) || video.duration <= 0) {
      return;
    }

    if (video.currentTime > 0.5 && video.duration - video.currentTime > 1) {
      lastCleanYouTubeTime = Math.floor(video.currentTime);
      const videoId = new URL(location.href).searchParams.get("v");
      if (videoId) {
        try {
          sessionStorage.setItem("blokator:last-clean:" + videoId, String(lastCleanYouTubeTime));
        } catch {
        }
      }
    }
  }

  function tryYouTubeAdReloadBypass() {
    if (location.pathname !== "/watch") {
      return false;
    }

    const now = Date.now();
    if (now - lastYouTubeAdReloadAt < 900) {
      return false;
    }

    const url = new URL(location.href);
    const videoId = url.searchParams.get("v");
    if (!videoId) {
      return false;
    }

    const key = "blokator:ad-reload:" + videoId;
    let state = { count: 0, firstAt: now };
    try {
      state = JSON.parse(sessionStorage.getItem(key) || JSON.stringify(state));
    } catch {
    }

    if (!state.firstAt || now - state.firstAt > 60000) {
      state = { count: 0, firstAt: now };
    }

    if (state.count >= 5) {
      return false;
    }

    state.count++;
    lastYouTubeAdReloadAt = now;
    try {
      sessionStorage.setItem(key, JSON.stringify(state));
    } catch {
    }

    let cleanTime = lastCleanYouTubeTime;
    try {
      cleanTime = Math.max(cleanTime, Number(sessionStorage.getItem("blokator:last-clean:" + videoId) || 0));
    } catch {
    }

    if (cleanTime > 3) {
      url.searchParams.set("t", String(Math.max(0, cleanTime - 1)));
    } else {
      url.searchParams.delete("t");
    }

    url.searchParams.set("blokator_reload", String(now));
    url.hash = "";
    location.replace(url.toString());
    return true;
  }

  function applyYouTubeVideoBlackout() {
    document.documentElement.classList.add("blokator-youtube-ad-active");
    document.querySelectorAll(".html5-video-player video, video.html5-main-video")
      .forEach((video) => video.classList.add("blokator-youtube-video-blackout"));
  }

  function clearYouTubeVideoBlackout() {
    document.documentElement.classList.remove("blokator-youtube-ad-active");
    document.querySelectorAll(".blokator-youtube-video-blackout")
      .forEach((video) => video.classList.remove("blokator-youtube-video-blackout"));
  }

  function isClickableButton(element) {
    const rect = element.getBoundingClientRect();
    if (rect.width < 20 || rect.height < 12) {
      return false;
    }

    const style = getComputedStyle(element);
    return style.display !== "none" &&
      style.visibility !== "hidden" &&
      Number(style.opacity || "1") > 0.05 &&
      rect.bottom >= -20 &&
      rect.top <= innerHeight + 20;
  }

  function scanBlackFilter() {
    const covered = document.querySelectorAll(".blokator-black-filtered");
    if (!settings.blackFilterEnabled) {
      covered.forEach(uncover);
      return;
    }

    const candidates = document.querySelectorAll("img, video, iframe, picture, [style*='background-image']");
    candidates.forEach((element) => {
      if (!isVisibleMedia(element)) {
        return;
      }

      const score = riskScore(element);
      const threshold = settings.blackFilterMode === "strict" ? 2 : 3;
      if (score >= threshold) {
        cover(element);
      }
    });
  }

  function riskScore(element) {
    let score = 0;
    const text = collectText(element);

    for (const pattern of highRisk) {
      if (pattern.test(text)) {
        score += 3;
      }
    }

    for (const pattern of mediumRisk) {
      if (pattern.test(text)) {
        score += 1;
      }
    }

    if (isRiskyHost(location.hostname)) {
      score += 2;
    }

    if (settings.blackFilterMode === "strict") {
      score += visualSkinScore(element);
    }

    return Math.min(score, 9);
  }

  function collectText(element) {
    const parts = [
      location.href,
      document.title,
      attr(element, "src"),
      attr(element, "currentSrc"),
      attr(element, "poster"),
      attr(element, "alt"),
      attr(element, "title"),
      attr(element, "aria-label"),
      attr(element, "class"),
      attr(element, "id")
    ];

    const link = element.closest("a");
    const figure = element.closest("figure, article, section, div");
    if (link) {
      parts.push(link.href, link.textContent?.slice(0, 500) || "");
    }
    if (figure) {
      parts.push(figure.textContent?.slice(0, 1200) || "");
    }

    const style = getComputedStyle(element);
    parts.push(style.backgroundImage || "");

    return parts.filter(Boolean).join(" ").replace(/[_-]+/g, " ");
  }

  function attr(element, name) {
    if (name === "currentSrc") {
      return element.currentSrc || "";
    }

    return element.getAttribute?.(name) || "";
  }

  function isRiskyHost(hostname) {
    return /(^|\.)onlyfans\.com$/i.test(hostname) ||
      /(^|\.)redgifs\.com$/i.test(hostname) ||
      /(^|\.)xvideos\.com$/i.test(hostname) ||
      /(^|\.)xnxx\.com$/i.test(hostname) ||
      /(^|\.)pornhub\.com$/i.test(hostname) ||
      /(^|\.)xhamster\.com$/i.test(hostname);
  }

  function visualSkinScore(element) {
    if (!(element instanceof HTMLImageElement || element instanceof HTMLVideoElement)) {
      return 0;
    }

    const rect = element.getBoundingClientRect();
    if (rect.width < 140 || rect.height < 140) {
      return 0;
    }

    try {
      const canvas = document.createElement("canvas");
      const size = 48;
      canvas.width = size;
      canvas.height = size;
      const ctx = canvas.getContext("2d", { willReadFrequently: true });
      ctx.drawImage(element, 0, 0, size, size);
      const pixels = ctx.getImageData(0, 0, size, size).data;
      let skin = 0;
      let total = 0;

      for (let index = 0; index < pixels.length; index += 16) {
        const r = pixels[index];
        const g = pixels[index + 1];
        const b = pixels[index + 2];
        const a = pixels[index + 3];
        if (a < 128) {
          continue;
        }

        total++;
        if (looksLikeSkin(r, g, b)) {
          skin++;
        }
      }

      if (total === 0) {
        return 0;
      }

      const ratio = skin / total;
      if (ratio > 0.56) {
        return 3;
      }
      if (ratio > 0.38) {
        return 2;
      }
      if (ratio > 0.26) {
        return 1;
      }
    } catch {
      return 0;
    }

    return 0;
  }

  function looksLikeSkin(r, g, b) {
    const max = Math.max(r, g, b);
    const min = Math.min(r, g, b);
    return r > 70 &&
      g > 35 &&
      b > 20 &&
      r > g &&
      g > b &&
      max - min > 15 &&
      Math.abs(r - g) > 10;
  }

  function isVisibleMedia(element) {
    const rect = element.getBoundingClientRect();
    if (rect.width < 80 || rect.height < 80) {
      return false;
    }

    if (rect.bottom < -200 || rect.top > innerHeight + 200) {
      return false;
    }

    const style = getComputedStyle(element);
    return style.display !== "none" && style.visibility !== "hidden" && Number(style.opacity || "1") > 0.05;
  }

  function cover(element) {
    if (element.classList.contains("blokator-black-filtered")) {
      return;
    }

    element.classList.add("blokator-black-filtered");
    element.setAttribute("data-blokator-filter", "covered");
    element.setAttribute("title", "Blokator: sakriven sumnjiv sadrzaj");
  }

  function uncover(element) {
    element.classList.remove("blokator-black-filtered");
    element.removeAttribute("data-blokator-filter");
  }

  function injectStyle() {
    const style = document.createElement("style");
    style.textContent = `
      .blokator-black-filtered {
        filter: brightness(0) contrast(1) !important;
        opacity: 1 !important;
        background: #000 !important;
        background-image: none !important;
        color: transparent !important;
      }
      .blokator-ad-hidden {
        display: none !important;
        visibility: hidden !important;
      }
      .blokator-youtube-ad-cover {
        position: absolute !important;
        inset: 0 !important;
        z-index: 2147483646 !important;
        display: flex !important;
        align-items: center !important;
        justify-content: center !important;
        background: #000 !important;
        color: #d8f3ff !important;
        font: 700 18px Segoe UI, Arial, sans-serif !important;
        pointer-events: none !important;
      }
      .blokator-youtube-ad-player {
        position: relative !important;
        background: #000 !important;
      }
      html.blokator-youtube-ad-active .html5-video-player.ad-showing video,
      html.blokator-youtube-ad-active .html5-video-player.ad-interrupting video,
      html.blokator-youtube-ad-active .html5-video-player.ad-created video,
      .blokator-youtube-video-blackout {
        opacity: 0 !important;
        visibility: hidden !important;
        filter: brightness(0) contrast(0) !important;
      }
    `;
    document.documentElement.appendChild(style);
  }
})();
