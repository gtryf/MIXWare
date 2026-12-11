import type { StoreState } from '../state';

export function renderMessages(root: HTMLElement, s: StoreState): void {
  const list = root.querySelector<HTMLOListElement>('ol')!;
  if (list.childElementCount === s.messages.length) return;
  list.replaceChildren(...s.messages.map((m) => Object.assign(document.createElement('li'), { textContent: m })));
  list.lastElementChild?.scrollIntoView({ block: 'nearest' });
}
