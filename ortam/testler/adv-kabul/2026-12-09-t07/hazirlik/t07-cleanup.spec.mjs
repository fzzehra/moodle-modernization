// T-ADV-07 temizlik (depo dışı): hazırlıkta oluşturulan dersler (ters sıra) ve kategori silinir.
// Talep tarihsel kayıttır ve silinmez (U-8). Kural oluşturulmadığı için önce kural silme gerekmez.
import { test, expect } from '@playwright/test';
import { credentials, readState, saveState, session } from '../t07-helpers.mjs';

test('T-ADV-07 temizlik', async ({ browser }) => {
  const c = await credentials();
  const state = await readState();
  const admin = await session(browser, c.username, c.password);
  for (const course of [...state.courses].reverse())
    expect((await admin.api.delete(`/api/v1/courses/${course.id}`, { headers: admin.headers })).status()).toBe(204);
  if (state.categoryId)
    expect((await admin.api.delete(`/api/v1/categories/${state.categoryId}`, { headers: admin.headers })).status()).toBe(204);
  state.cleaned = true;
  await saveState(state);
  await admin.context.close();
});
