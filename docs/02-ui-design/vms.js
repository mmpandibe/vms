// Mockup behaviour only: menus and sample interactions. No data is sent anywhere.
(() => {
  const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const b = document.body.dataset;
  const svg = (d, c = '') => `<svg class="${c}" aria-hidden="true" viewBox="0 0 24 24"><path d="${d}"/></svg>`;
  const icon = { Onboarding: 'M5 5h4v4H5zM15 15h4v4h-4zM9 7h8v8', Assessments: 'M9 4h6v3H9zM6 5h12v16H6zM9 13l2 2 4-4', Reports: 'M6 3h9l4 4v14H6zM9 12h6M9 16h6', Customers: 'M4 21V4h9v17M13 9h7v12M7 8h3M7 12h3', Users: 'M9 11a4 4 0 100-8 4 4 0 000 8zM2 21c0-6 14-6 14 0M17 8v6M14 11h6', Audit: 'M12 8v5l3 2M12 21a9 9 0 100-18 9 9 0 000 18z', Privacy: 'M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z', My: 'M4 6h16M4 12h16M4 18h10', Applications: 'M12 12a4 4 0 100-8 4 4 0 000 8zM4 21c0-5 16-5 16 0', Allocation: 'M4 5h7v14H4zM13 5h7v8h-7z', Feedback: 'M4 5h16v11H9l-5 4z', Home: 'M3 11l9-8 9 8v10H3z', Registration: 'M4 20l1-4L16 5l3 3L8 19zM14 7l3 3', Work: 'M3 7h18v13H3zM9 7V4h6v3', Vendors: 'M12 12a4 4 0 100-8 4 4 0 000 8zM4 21c0-5 16-5 16 0', Performance: 'M4 20V10M10 20V4M16 20v-8M22 20H2', Invoices: 'M6 3h12v18l-3-2-3 2-3-2-3 2zM9 8h6', Help: 'M12 21a9 9 0 100-18 9 9 0 000 18zM12 16v1M12 13c0-3 3-2 3-5a3 3 0 00-6 0' };
  const sets = {
    vendor: { Work: [['My work', 'vendor-home.html'], ['Assessments'], ['Feedback'], ['Invoices']], Account: [['Registration', 'review.html'], ['Onboarding status', 'onboarding.html'], ['Privacy requests'], ['Help']] },
    staff: { Work: [['Applications', 'applications.html'], ['Allocation', 'allocation.html'], ['Feedback', 'feedback.html'], ['Invoices', 'invoices.html']], Insights: [['Performance', 'performance.html'], ['Reports']], Admin: [['Customers and jobs'], ['Users and roles'], ['Audit log'], ['Privacy requests']] }
  };
  if (b.area) {
    const main = $('main'), shell = document.createElement('div'), body = document.createElement('div');
    shell.className = 'shell'; body.className = 'body';
    const link = ([l, h]) => { const i = svg(icon[l.split(' ')[0]]); return `<li>${h ? `<a href="${h}"${l === b.current ? ' aria-current="page"' : ''}>${i}<span class="lb">${l}</span></a>` : `<span class="off">${i}<span class="lb">${l}<span class="vh"> (not in this mockup)</span></span></span>`}</li>`; };
    const groups = Object.entries(sets[b.area]).map(([g, xs]) => `<h2 id="g-${g}">${g}</h2><ul aria-labelledby="g-${g}">${xs.map(link).join('')}</ul>`).join('');
    shell.innerHTML = `<header class="side" id="side"><div class="brand"><span class="logo" aria-hidden="true">V</span><span class="nm">VMS</span><button type="button" class="btn" id="toggle" aria-controls="side" aria-expanded="true"><svg aria-hidden="true" viewBox="0 0 24 24"><path d="M4 4h16v16H4zM9 4v16"/><path id="toggle-arrow" d="M16 9l-3 3 3 3"/></svg><span class="lb tipb"></span></button></div><nav aria-label="Main">${groups}</nav></header>`;
    body.innerHTML = `<div class="top"><div class="search" role="search"><svg aria-hidden="true" viewBox="0 0 24 24"><path d="M11 18a7 7 0 100-14 7 7 0 000 14zM16 16l5 5"/></svg><label class="vh" for="q">Search this page's records</label><input id="q" type="search" autocomplete="off" placeholder="Search this page's records"></div><span><span class="pill">Sample data</span><span>${b.who}</span><a href="index.html">Sign out</a></span></div>`;
    if (b.crumb.includes('<a')) { const c = document.createElement('nav'); c.setAttribute('aria-label', 'Breadcrumb'); c.innerHTML = b.crumb; main.prepend(c); }
    main.before(shell); shell.append(body); body.append(main);
    const key = 'vms-menu', tg = $('#toggle', shell);
    const menu = (open) => {
      shell.classList.toggle('rail', !open); tg.setAttribute('aria-expanded', open);
      $('.lb', tg).textContent = open ? 'Collapse menu' : 'Expand menu';
      $('#toggle-arrow', tg).setAttribute('d', open ? 'M16 9l-3 3 3 3' : 'M13 9l3 3-3 3');
    };
    let saved = null; try { saved = localStorage.getItem(key); } catch { /* storage is off */ }
    menu(saved ? saved === 'open' : !matchMedia('(max-width: 860px)').matches);
    tg.addEventListener('click', () => { const open = shell.classList.contains('rail'); menu(open); try { localStorage.setItem(key, open ? 'open' : 'closed'); } catch { /* storage is off */ } });
    // Escape closes a tooltip without moving the pointer or focus
    document.addEventListener('keydown', (e) => { if (e.key === 'Escape') shell.classList.add('notip'); });
    ['mouseover', 'focusin'].forEach((n) => $('#side', shell).addEventListener(n, (e) => { const a = e.target.closest('a,.off,#toggle'); if (a && a !== shell.tip) { shell.tip = a; shell.classList.remove('notip'); } }));
    ['mouseleave', 'focusout'].forEach((n) => $('#side', shell).addEventListener(n, () => { shell.tip = null; }));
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
  on('[data-re]', (e) => { const s = document.createElement('span'); s.tabIndex = -1; s.textContent = 'Next: choose a vendor and give a reason'; e.replaceWith(s); s.focus(); });
  on('#confirm', () => { $('#rate-a').hidden = true; $('#rate-ok').textContent = 'Confirmed by you. The vendor can now see and contest them.'; });
  // ---- ticket queue ----
  const trs = $$('tr[data-key]');
  if (trs.length) {
    const board = $('#board');
    const pane = (k, focus) => {
      $$('[data-detail]').forEach((d) => { d.hidden = d.dataset.detail !== k; });
      trs.forEach((r) => { const s = r.dataset.key === k; r.classList.toggle('sel', s); $('[data-open]', r).setAttribute('aria-current', s); });
      if (focus) $('#t-' + k).focus();
    };
    const visible = () => { const q = $('#q').value.toLowerCase(), s = $('#fs').value, p = $('#fp').value; return trs.filter((r) => (!q || r.textContent.toLowerCase().includes(q)) && (!s || r.dataset.st === s) && (!p || r.dataset.pr === p)); };
    const count = (i) => { const m = new Map(); trs.forEach((r) => m.set(r.dataset[i], (m.get(r.dataset[i]) || 0) + 1)); return [...m]; };
    const card = (t, inner) => `<section class="glass" aria-label="${t}"><h2 class="lab">${t}</h2>${inner}</section>`;
    const meters = (xs) => xs.map(([l, n]) => `<div class="m"><span>${l}</span><span>${n}</span><span class="bar" aria-hidden="true"><i style="width:${Math.round(100 * n / trs.length)}%"></i></span></div>`).join('');
    const summary = () => { const late = trs.filter((r) => r.children[5].querySelector('.red')).length, high = trs.filter((r) => r.dataset.pr === 'High').length; $('#sum').innerHTML = card('Needs attention', `<span class="big">${high}</span><span>high priority</span><span class="small muted">${late} overdue</span>`) + card('By status', meters(count('st'))) + card('By priority', meters(count('pr'))); };
    const draw = () => {
      summary();
      const v = visible(); trs.forEach((r) => { r.hidden = !v.includes(r); });
      $('#qc').textContent = `${v.length} of ${trs.length} shown`;
      if (!board) return;
      board.innerHTML = board.dataset.cols.split('|').map((c) => {
        const it = v.filter((r) => r.dataset.st === c);
        return `<section class="col" aria-label="${c}"><h3>${c} (${it.length})</h3>${it.map((r) => `<article class="tk"><a href="#${r.dataset.key}" data-card="${r.dataset.key}">${r.dataset.key}</a><span>${r.children[1].innerHTML}</span><span class="row between">${r.children[3].innerHTML}<span class="small">${r.children[5].innerHTML}</span></span></article>`).join('')}</section>`;
      }).join('');
      $$('[data-card]').forEach((x) => { x.onclick = (e) => { e.preventDefault(); pane(x.dataset.card, true); }; });
    };
    $$('[data-open]').forEach((x) => { x.onclick = (e) => { e.preventDefault(); pane(x.dataset.open, true); }; });
    ['#q', '#fs', '#fp'].forEach((i) => $(i).addEventListener('input', draw));
    on('#clear', () => { ['#q', '#fs', '#fp'].forEach((i) => { $(i).value = ''; }); draw(); });
    on('[data-view]', (e) => { const l = e.dataset.view === 'list'; $$('[data-view]').forEach((x) => { x.classList.toggle('on', x === e); x.setAttribute('aria-pressed', x === e); }); show('list', l); show('board', !l); });
    on('[data-to]', (e) => {
      const d = e.closest('[data-detail]'), r = trs.find((x) => x.dataset.key === d.dataset.detail), to = e.dataset.to;
      const was = r.dataset.st; r.dataset.st = to; const v = $('select[id^=v]', d); if (v && to === 'Assigned') { r.children[4].textContent = v.value; $$('.fields dd', d)[2].textContent = v.value; }
      [...$$('[data-status]', d), $('[data-status]', r)].forEach((p) => { p.textContent = to; p.className = 'pill blue'; });
      $('.said', d).textContent = was === to ? e.textContent + ': the next screen asks for a reason.' : `${d.dataset.detail} moved from ${was} to ${to}.`;
      const li = document.createElement('li'); li.innerHTML = '<b>You</b> '; li.append(`chose: ${e.textContent}`); $$('.log', d).pop().prepend(li); draw();
    });
    pane(trs[0].dataset.key); draw();
  }
  on('[data-comment]', (e) => { const x = $('#c-' + e.dataset.comment), s = e.parentElement.nextElementSibling; if (!x.value.trim()) { s.textContent = 'Write a comment first.'; x.focus(); return; } const li = document.createElement('li'); li.innerHTML = '<b>You</b> '; li.append('commented: ' + x.value); const root = e.closest('[data-detail],section'); $$('.log', root).pop().prepend(li); x.value = ''; s.textContent = 'Comment added.'; });
  // ---- onboarding flow graph ----
  const STEPS = [
    ['Sign-up', 'Vendor', 'Email confirmed and account created.', '28-Nov-2026'],
    ['Registration', 'Vendor', 'Form completed, security questions answered.', '29-Nov-2026'],
    ['NDA signed', 'Vendor', 'Non-disclosure agreement (NDA) signed in the portal.', '29-Nov-2026'],
    ['HR review', 'HR Team', 'HR checks the resume and the details.', '30-Nov-2026', 'Not accepted'],
    ['BU review', 'BU Head', 'The BU Head reviews this service.', '', 'Not accepted'],
    ['Assessment', 'Vendor', 'A test is assigned with a due date.', ''],
    ['Assessment review', 'BU Head', 'The BU Head checks the result.', '', 'Not passed'],
    ['Contract and rates', 'HR Team', 'HR agrees the contract and rates with you.', ''],
    ['Bank and capacity', 'Vendor', 'MSA (master service agreement) and SOW (statement of work) signed, bank and capacity details added.', ''],
    ['Active roster', 'System', 'Ready to receive files.', '']
  ];
  $$('.ob').forEach((o, n) => {
    const now = +o.dataset.now, staff = o.dataset.who === 'staff', pid = `obd${n}`;
    const nodes = STEPS.map(([name, own, , , out], i) => {
      const st = i < now ? 'done' : i === now ? 'now' : 'next';
      const mark = st === 'done' ? svg(tick) : `<span>${i + 1}</span>`;
      return `<li class="nd ${st}${out ? ' dec' : ''}"${st === 'now' ? ' aria-current="step"' : ''}><span class="dot" aria-hidden="true">${mark}</span><span class="tx"><button type="button" data-step="${i}" aria-expanded="false" aria-controls="${pid}">${name}</button><span class="st${st === 'now' ? '' : ' vh'}">${{ done: 'Done', now: 'Current', next: 'Not started' }[st]}</span></span>${out && st !== 'done' ? `<span class="br"><span class="vh">or </span>${out}</span>` : ''}</li>`;
    }).join('');
    const done = Math.min(now, STEPS.length);
    o.innerHTML = `<p class="small"><b>${done} of ${STEPS.length} steps done.</b> ${now < STEPS.length ? `Current step: ${STEPS[now][0]}, with ${STEPS[now][1] === 'Vendor' ? (staff ? 'the vendor' : 'you') : STEPS[now][1]}.` : 'Onboarding is complete.'}</p><ol>${nodes}</ol><div class="obd" id="${pid}" role="status" hidden></div>`;
    const d = $(`#${pid}`);
    $$('[data-step]', o).forEach((x) => x.addEventListener('click', () => {
      const open = x.getAttribute('aria-expanded') === 'true', [name, own, text, date, out] = STEPS[+x.dataset.step], i = +x.dataset.step;
      $$('[data-step]', o).forEach((y) => y.setAttribute('aria-expanded', 'false'));
      d.hidden = open; if (open) return;
      x.setAttribute('aria-expanded', 'true');
      const who = own === 'Vendor' ? (staff ? 'Vendor' : 'You') : own;
      const when = i < now ? (date ? `Done on ${date}.` : 'Done.') : i === now ? 'This is the current step.' : 'Not started yet.';
      const no = out && i >= now ? ` If ${out.toLowerCase()}, the vendor is emailed the reason${staff ? ', and only a Technology Admin can reopen the account' : ''}.` : '';
      d.textContent = `${i + 1}. ${name}. Responsible: ${who}. ${staff ? text.replace('with you', 'with the vendor') : text} ${when}${staff ? no : no.replace('the vendor is', 'you are')}`;
    }));
  });
})();
