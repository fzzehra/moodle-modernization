// Moodle sayfasının JavaScript işleri bitmeden yazılmaz ve tıklanmaz.
// M.util.pending_js tek başına yetmez: core/togglesensitive parola alanını şablon geldikten sonra outerHTML ile
// değiştirir (yazılan değer silinir) ve bu iş pending_js'e kaydedilmez. Bu yüzden göz düğmesi de beklenir.
export async function moodleReady(page, timeout) {
  await page.waitForFunction(() => {
    if (document.readyState !== 'complete' || window.M?.util?.pending_js?.length !== 0) return false;
    const togglesPassword = [...document.scripts].some(script => script.text.includes('core/togglesensitive'));
    return !togglesPassword || document.querySelector('.toggle-sensitive-btn') !== null;
  }, undefined, { timeout });
}

// İlk girişte açılan tanıtım turu sayfayı kapatır. "Got it" demek kullanıcı tercihi yazar; onun yerine
// yalnız demo tarayıcısında tur isteği "gösterilecek tur yok" diye yanıtlanır. Moodle'a bir şey yazılmaz.
export async function turuKapat(context) {
  await context.route(/tool_usertours_fetch_and_start_tour/, route => route.fulfill({ json: [{ error: false, data: {} }] }));
}
