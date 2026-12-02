// Mockup behaviour only: menus and sample interactions. No data is sent anywhere.
(() => {
  const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const b = document.body.dataset;
  const svg = (d, c = '') => `<svg class="${c}" aria-hidden="true" viewBox="0 0 24 24"><path d="${d}"/></svg>`;
  const icon = { Home: 'M3 11l9-8 9 8v10H3z', Registration: 'M6 3h12v18H6zM9 8h6M9 12h6', Work: 'M3 7h18v13H3zM9 7V4h6v3', Vendors: 'M12 12a4 4 0 100-8 4 4 0 000 8zM4 21c0-5 16-5 16 0', Performance: 'M4 20V10M10 20V4M16 20v-8M22 20H2', Invoices: 'M6 3h12v18l-3-2-3 2-3-2-3 2zM9 8h6', Help: 'M12 21a9 9 0 100-18 9 9 0 000 18zM12 16v1M12 13c0-3 3-2 3-5a3 3 0 00-6 0' };
  const sets = { vendor: [['Home', 'vendor-home.html'], ['Registration', 'review.html'], ['Work'], ['Invoices'], ['Help and privacy']], staff: [['Vendors', 'applications.html'], ['Work', 'allocation.html'], ['Performance', 'performance.html'], ['Invoices'], ['Help']] };
  if (b.area) {
    const main = $('main'), shell = document.createElement('div'), body = document.createElement('div');
    shell.className = 'shell'; body.className = 'body';
    const items = sets[b.area].map(([l, h]) => h ? `<a href="${h}"${l === b.current ? ' aria-current="page"' : ''}>${svg(icon[l.split(' ')[0]])}${l}</a>` : `<span class="off">${svg(icon[l.split(' ')[0]])}${l}</span>`).join('');
    shell.innerHTML = `<header class="side"><strong>VMS</strong><nav aria-label="Main">${items}</nav></header>`;
    body.innerHTML = `<div class="top"><nav aria-label="Breadcrumb">${b.crumb}</nav><span><span class="pill">Sample data</span><span>${b.who}</span><a href="index.html">Sign out</a></span></div>`;
    main.before(shell); shell.append(body); body.append(main);
  }
  $$('table').forEach((t) => {
    t.classList.add('st'); t.setAttribute('role', 'table');
    const heads = $$('thead th', t).map((h) => h.textContent);
    $$('thead,tbody', t).forEach((g) => g.setAttribute('role', 'rowgroup'));
    $$('tr', t).forEach((r) => { r.setAttribute('role', 'row'); [...r.children].forEach((c, i) => { c.setAttribute('role', c.tagName === 'TD' ? 'cell' : c.scope === 'col' ? 'columnheader' : 'rowheader'); if (c.tagName === 'TD') c.dataset.label = heads[i]; }); });
  });
  const on = (s, f) => $$(s).forEach((e) => e.addEventListener('click', () => f(e)));
  const show = (id, v) => { const e = $('#' + id); if (e) e.hidden = !v; };

  on('[data-filter]', (e) => {
    $$('[data-filter]').forEach((x) => { x.classList.toggle('on', x === e); x.setAttribute('aria-pressed', x === e); });
    const rows = $$('tbody tr'); rows.forEach((r) => { r.hidden = e.dataset.filter !== 'All' && r.dataset.stage !== e.dataset.filter; });
    $('#count').textContent = rows.filter((r) => !r.hidden).length + ' applications shown';
  });
  $$('[name=kind]').forEach((r) => r.addEventListener('change', () => { const c = $('#k-co').checked; show('company', c); $('#ctry-l').textContent = c ? 'Country of registration' : 'Country of residence'; }));
  on('#showpw', (e) => { $('#pw').type = e.checked ? 'text' : 'password'; });
  on('#send', () => {
    const m = $('#email'), good = /^\S+@\S+\.\S+$/.test(m.value);
    m.setAttribute('aria-invalid', !good); $('#email-e').textContent = good ? '' : 'Enter an email address like name@example.com';
    if (good) { show('s1', false); show('s2', true); $('#sent').textContent = 'If ' + m.value + ' can be used, a code is on its way.'; $('#otp').focus(); } else m.focus();
  });
  let timer;
  on('#choose', () => { show('pick', false); show('chosen', true); });
  on('#remove', () => { clearTimeout(timer); ['chosen', 'reading', 'finished'].forEach((x) => show(x, false)); show('pick', true); show('read', true); });
  on('#read', () => { show('read', false); show('reading', true); timer = setTimeout(() => { show('reading', false); show('finished', true); }, 3000); });
  on('#stop', () => { clearTimeout(timer); show('reading', false); show('read', true); });

  const spark = 'M12 3l2 7 7 2-7 2-2 7-2-7-7-2 7-2z', tick = 'M5 12l5 5 9-10', cross = 'M6 6l12 12M18 6L6 18';
  $$('.ai[data-mark] > :first-child').forEach((e) => e.insertAdjacentHTML('afterbegin', svg(spark)));
  const rows = $$('[data-s]');
  const left = () => rows.filter((r) => r.dataset.s === 'suggested');
  const progress = () => { const p = $('#prog'); if (p) p.textContent = `${left().length} of ${rows.length} suggestions still to review`; };
  const setState = (r, st) => {
    r.dataset.s = st; const n = $('.note', r);
    const m = { accepted: ['green', tick, 'Accepted'], edited: ['green', tick, 'Changed by you'], cleared: ['', cross, 'Cleared'] }[st];
    n.className = 'note pill ' + m[0]; n.innerHTML = svg(m[1], 'ico') + m[2];
    $('.acts', r).hidden = true; $('input', r).removeAttribute('aria-invalid'); $('.err', r).textContent = ''; progress();
  };
  rows.forEach((r) => {
    const i = $('input', r), n = $('.note', r), l = $('label', r).textContent;
    n.id = i.id + '-n'; i.setAttribute('aria-describedby', n.id); n.className = 'note pill amber';
    n.innerHTML = svg(spark, 'ico') + 'Suggested: ' + n.textContent;
    const [a, c] = $$('.acts button', r); a.setAttribute('aria-label', 'Accept ' + l); c.setAttribute('aria-label', 'Clear ' + l);
    a.onclick = () => { setState(r, 'accepted'); i.focus(); }; c.onclick = () => { i.value = ''; setState(r, 'cleared'); i.focus(); }; i.oninput = () => setState(r, 'edited');
  });
  progress();
  on('#next', () => {
    const p = left(); show('done', !p.length); show('errs', !!p.length);
    $('#errlist').innerHTML = p.map((r) => `<li><a href="#${$('input', r).id}">${$('label', r).textContent}</a></li>`).join('');
    p.forEach((r) => { $('input', r).setAttribute('aria-invalid', true); $('.err', r).textContent = 'Accept, change or clear this suggestion.'; });
    (p.length ? $('#errs') : $('#done')).focus();
  });
  $$('[name=dec]').forEach((r) => r.addEventListener('change', () => { const j = $('#d-rej').checked; show('f-due', !j); show('f-why', j); $('#decide').textContent = j ? 'Review and reject' : 'Review and assign assessment'; $('#saved').textContent = ''; }));
  on('#decide', () => { $('#saved').textContent = 'Saved in this mockup. The real screen shows a review step first.'; });
  on('#assign', () => { $('#assign-f').hidden = true; $('#assigned').textContent = 'Assigned by you. ' + $('#v113').value + ' will be emailed.'; $('#wait').textContent = 'No files are waiting'; });
  on('[data-re]', (e) => { const s = document.createElement('span'); s.tabIndex = -1; s.textContent = 'Next: choose a vendor and give a reason'; e.replaceWith(s); s.focus(); });
  on('#confirm', () => { $('#rate-a').hidden = true; $('#rate-ok').textContent = 'Confirmed by you. The vendor can now see and contest them.'; });
})();
