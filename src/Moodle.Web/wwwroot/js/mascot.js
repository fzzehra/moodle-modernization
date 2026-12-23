// YZ destekli (Claude Code): maskot "Bilge" (Layout/Mascot.razor): tıklayınca el sallar, başarı bildirimlerine tepki verir,
// içeriği örtmemek için gerekirse kaybolur. <head>'de çalışır; data-mascot ilk boyamada yazılır, tarama DOMContentLoaded'dadır.
// Tepkiler sayfa kodunu değiştirmeden mevcut başarı bildirimlerinden (p.crs-notice[role=status]) algılanır. Eşleşmeler İngilizce
// sabit dizelere bağlıdır (arayüz İngilizce); sayfa dosyalarına dokunmamak için kabul edilen sınırlamadır.
(function () {
    'use strict';
    if (window.__moodleMascot) return;
    window.__moodleMascot = true;

    var root = document.documentElement, KEY = 'moodle-mascot';
    var reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
    var enabled = true;
    try { if (localStorage.getItem(KEY) === 'off') enabled = false; } catch (e) { }
    // Otomasyonda (navigator.webdriver) süslü efektler varsayılan kapalıdır: tam ekran tuval ve animasyonlar başsız tarayıcıda
    // yazılım çiziminde ana iş parçacığını doldurur ve uzun e2e senaryolarını yavaşlatır. Efekt testleri localStorage
    // 'moodle-fx-automation' = 'on' ile açıkça açar. Gerçek kullanıcılar (webdriver false) etkilenmez.
    var automated = false;
    try { automated = (window.navigator || {}).webdriver === true && localStorage.getItem('moodle-fx-automation') !== 'on'; }
    catch (e) { automated = (window.navigator || {}).webdriver === true; }
    if (automated) enabled = false;

    // SubmissionForm.razor ("Submission sent."), GradeEditor.razor ("Grade saved…"), AdvisorRequests.razor ("Request approved; …").
    var RULES = [
        { re: /^Submission sent\b/, reaction: 'jump' },
        { re: /^Grade saved\b/, reaction: 'thumb' },
        { re: /^Request approved\b/, reaction: 'cheer' }
    ];
    var DURATION = { wave: 1800, jump: 1000, thumb: 2300, cheer: 2100 };
    var navType = '';
    try { var entry = window.performance.getEntriesByType('navigation')[0]; navType = entry ? entry.type : ''; } catch (e) { }

    // Yalnız fark varsa yazar: gelişmiş gezinme html özniteliklerini sunucu HTML'ine döndürürse geri koyar.
    function applyAttribute() {
        var now = root.getAttribute('data-mascot');
        if (!enabled) { if (now !== 'off') root.setAttribute('data-mascot', 'off'); }
        else if (now !== null) root.removeAttribute('data-mascot');
    }
    applyAttribute();
    new MutationObserver(applyAttribute).observe(root, { attributes: true, attributeFilter: ['data-mascot'] });

    function owl() { return document.querySelector('.app-mascot'); }

    // ---- Konfeti: tek canvas, süre rAF zaman damgasıyla ölçülür ----
    var DURATION_CONFETTI = 1500, canvas = null, context = null, pieces = [], raf = 0, started = 0;

    function stopConfetti() {
        if (raf) window.cancelAnimationFrame(raf);
        raf = 0; pieces = []; started = 0;
        if (canvas && canvas.parentNode) canvas.parentNode.removeChild(canvas);
    }

    function colorsNow() {
        var style = window.getComputedStyle(root);
        return ['--accent', '--season-sun', '--season-petal-a', '--season-wing-a', '--season-leaf-c']
            .map(function (n) { return style.getPropertyValue(n).trim() || '#888'; });
    }

    function stepConfetti(now) {
        raf = 0;
        if (!started) started = now;
        var t = now - started;
        if (t >= DURATION_CONFETTI || document.hidden) { stopConfetti(); return; }
        raf = window.requestAnimationFrame(stepConfetti);
        var s = t / 1000, fade = t > 1100 ? 1 - (t - 1100) / 400 : 1;
        context.clearRect(0, 0, canvas.width, canvas.height);
        context.globalAlpha = Math.max(0, fade);
        pieces.forEach(function (p) {
            context.save();
            context.translate(p.x + p.vx * s, p.y + p.vy * s + 700 * s * s);
            context.rotate(p.rot + p.vr * s);
            context.fillStyle = p.color;
            context.fillRect(-p.w / 2, -p.h / 2, p.w, p.h);
            context.restore();
        });
        context.globalAlpha = 1;
    }

    function burst(x, y) {
        if (reduced.matches || document.hidden || !document.body) return;
        if (!canvas) {
            canvas = document.createElement('canvas');
            canvas.className = 'app-confetti';
            canvas.setAttribute('aria-hidden', 'true');
            context = canvas.getContext('2d');
        }
        if (!canvas.parentNode) document.body.appendChild(canvas);
        canvas.width = window.innerWidth; canvas.height = window.innerHeight;
        var palette = colorsNow();
        if (raf) window.cancelAnimationFrame(raf);
        pieces = [];
        for (var i = 0; i < 60; i++) {
            var angle = (200 + Math.random() * 60) * Math.PI / 180, speed = 350 + Math.random() * 500;
            pieces.push({ x: x, y: y, vx: Math.cos(angle) * speed, vy: Math.sin(angle) * speed, rot: Math.random() * 6.28, vr: (Math.random() - 0.5) * 12,
                w: 5 + Math.random() * 4, h: 3 + Math.random() * 3, color: palette[i % palette.length] });
        }
        started = 0;
        raf = window.requestAnimationFrame(stepConfetti);
    }

    // ---- Tepkiler ----
    var timer = 0, current = '';
    function react(name) {
        var el = owl();
        if (!enabled || reduced.matches || !el) return;
        if (current) el.classList.remove('is-' + current);
        window.clearTimeout(timer);
        current = name;
        el.classList.add('is-' + name);
        timer = window.setTimeout(function () { el.classList.remove('is-' + name); current = ''; }, DURATION[name]);
        if (name === 'jump') {
            var r = el.getBoundingClientRect();
            burst(r.width ? r.left + r.width / 2 : window.innerWidth - 60, r.width ? r.top + r.height / 2 : window.innerHeight - 60);
        }
    }

    // ---- Başarı bildirimleri ----
    var seen = new WeakMap();
    function scan(initial) {
        document.querySelectorAll('p.crs-notice[role="status"]').forEach(function (el) {
            var text = (el.textContent || '').trim();
            if (seen.get(el) === text) return;
            seen.set(el, text);
            // Yeniden yükleme ve geri/ileri'de ilk taramada bulunan mesaj eskidir: yalnız kaydedilir. Yeni POST yanıtı 'navigate' gelir.
            if (initial && navType !== 'navigate') return;
            for (var i = 0; i < RULES.length; i++) if (RULES[i].re.test(text)) { react(RULES[i].reaction); break; }
        });
    }

    // ---- İçeriğin üstündeyken yarı saydam ----
    // Maskot kaybolmaz: altında etkileşimli öğe ya da metin varken yarı saydam olur (is-over) ve tıklamayı geçirir.
    // Fare üstüne gelince (is-peek), odaktayken ve tepki verirken tam görünür.
    var checkTimer = 0, clear = 0, over = false, overRect = null;
    var INTERACTIVE = 'main a, main button, main input, main select, main textarea, main summary, main label, main [role="button"], footer a, footer button';

    function hasOwnText(el) {
        for (var c = el.firstChild; c; c = c.nextSibling) if (c.nodeType === 3 && c.nodeValue.trim()) return true;
        return false;
    }
    function covering(el) {
        var r = el.getBoundingClientRect();
        if (!r.width) return false;
        var list = document.querySelectorAll(INTERACTIVE);
        for (var i = 0; i < list.length; i++) {
            var b = list[i].getBoundingClientRect();
            if (b.width && b.height && b.left < r.right && b.right > r.left && b.top < r.bottom && b.bottom > r.top) return true;
        }
        for (var gx = 0; gx < 3; gx++) for (var gy = 0; gy < 3; gy++) {
            var hit = document.elementsFromPoint(r.left + r.width * (0.15 + gx * 0.35), r.top + r.height * (0.15 + gy * 0.35))
                .filter(function (n) { return !el.contains(n); })[0];
            if (hit && hasOwnText(hit)) return true;
        }
        return false;
    }
    function runCheck() {
        checkTimer = 0;
        var el = owl();
        if (!el) return;
        if (covering(el)) { clear = 0; over = true; }
        else if (over && ++clear >= 2) over = false;
        else if (over) { checkTimer = window.setTimeout(runCheck, 150); }
        if (el.classList.contains('is-over') !== over) el.classList.toggle('is-over', over);
        if (!over && el.classList.contains('is-peek')) el.classList.remove('is-peek');
        overRect = over ? el.getBoundingClientRect() : null;
    }
    function scheduleCheck() { if (!checkTimer) checkTimer = window.setTimeout(runCheck, 150); }
    // Yalnız yarı saydamken ve yalnız dikdörtgen karşılaştırması yapar; yerleşim okumaz.
    document.addEventListener('pointermove', function (event) {
        if (!overRect) return;
        var el = owl();
        if (!el) return;
        var inside = event.clientX >= overRect.left && event.clientX <= overRect.right && event.clientY >= overRect.top && event.clientY <= overRect.bottom;
        if (el.classList.contains('is-peek') !== inside) el.classList.toggle('is-peek', inside);
    }, { passive: true });
    // Fare pencereden çıkınca pointermove gelmez: peek takılı kalmasın.
    document.addEventListener('pointerout', function (event) {
        if (event.relatedTarget) return;
        var el = owl();
        if (el && el.classList.contains('is-peek')) el.classList.remove('is-peek');
    });

    // ---- Menü ----
    function syncUi() {
        var button = document.querySelector('[data-mascot-toggle]');
        if (button && button.getAttribute('aria-pressed') !== String(enabled)) button.setAttribute('aria-pressed', String(enabled));
    }
    document.addEventListener('click', function (event) {
        var target = event.target;
        if (!target.closest) return;
        if (target.closest('[data-mascot-toggle]')) {
            if (automated) return;
            enabled = !enabled;
            try { localStorage.setItem(KEY, enabled ? 'on' : 'off'); } catch (e) { }
            applyAttribute(); syncUi();
            if (!enabled) stopConfetti(); else scheduleCheck();
            return;
        }
        if (target.closest('[data-mascot]')) react('wave');
    });
    document.addEventListener('visibilitychange', function () { if (document.hidden) stopConfetti(); });

    function start() {
        syncUi();
        scan(true);
        scheduleCheck();
        var pending = false;
        new MutationObserver(function (records) {
            var relevant = records.some(function (r) {
                if (r.type === 'attributes') return true;
                var nodes = Array.prototype.slice.call(r.addedNodes).concat(Array.prototype.slice.call(r.removedNodes));
                return !nodes.length || nodes.some(function (n) { return n !== canvas; });
            });
            if (!relevant || pending) return;
            pending = true;
            window.requestAnimationFrame(function () { pending = false; syncUi(); scan(false); scheduleCheck(); });
        }).observe(document.body, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ['aria-pressed'] });
        window.addEventListener('scroll', scheduleCheck, { capture: true, passive: true });
        window.addEventListener('resize', scheduleCheck, { passive: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();
