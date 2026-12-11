// Help on hover and on keyboard focus: any element with data-help gets a short note beside it.
// One note exists at a time; it is tied to its element by aria-describedby while shown.

const DELAY_MS = 400;

export function bindHints(doc: Document = document): void {
  const tip = doc.createElement('div');
  tip.id = 'hint';
  tip.className = 'hint';
  tip.setAttribute('role', 'tooltip');
  tip.hidden = true;
  doc.body.append(tip);

  let owner: HTMLElement | null = null;
  let timer: ReturnType<typeof setTimeout> | null = null;

  const helpOf = (target: EventTarget | null) =>
    target instanceof Element ? target.closest<HTMLElement>('[data-help]') : null;

  function place(el: HTMLElement): void {
    const r = el.getBoundingClientRect();
    const t = tip.getBoundingClientRect();
    const margin = 8;
    let top = r.bottom + margin;
    if (top + t.height > innerHeight - margin) top = Math.max(margin, r.top - t.height - margin);
    let left = r.left + r.width / 2 - t.width / 2;
    left = Math.min(Math.max(margin, left), innerWidth - t.width - margin);
    tip.style.top = `${Math.round(top)}px`;
    tip.style.left = `${Math.round(left)}px`;
  }

  function show(el: HTMLElement): void {
    const text = el.dataset.help;
    if (!text || doc.querySelector('dialog[open]')) return;
    if (owner && owner !== el) owner.removeAttribute('aria-describedby');
    owner = el;
    tip.textContent = text;
    tip.hidden = false;
    el.setAttribute('aria-describedby', tip.id);
    place(el);
  }

  function hide(): void {
    if (timer) clearTimeout(timer);
    timer = null;
    tip.hidden = true;
    owner?.removeAttribute('aria-describedby');
    owner = null;
  }

  doc.addEventListener('pointerover', (e) => {
    const el = helpOf(e.target);
    if (el === owner) return;
    if (timer) clearTimeout(timer);
    if (!el) {
      if (owner && owner !== doc.activeElement) hide();
      return;
    }
    // Moving from one note to the next shows it at once; the first waits a moment.
    if (owner) show(el);
    else timer = setTimeout(() => show(el), DELAY_MS);
  });
  doc.addEventListener('pointerleave', hide);
  doc.addEventListener('focusin', (e) => {
    const el = helpOf(e.target);
    if (el && (e.target as Element).matches(':focus-visible')) show(el);
    else if (owner) hide();
  });
  doc.addEventListener('focusout', () => hide());
  doc.addEventListener('pointerdown', () => hide());
  doc.addEventListener('scroll', () => hide(), true);
  doc.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && owner) hide();
  });
}

/** Sets an element's note; an empty text removes it. */
export function setHelp(el: HTMLElement, text: string | null): void {
  if (text) el.dataset.help = text;
  else delete el.dataset.help;
}
