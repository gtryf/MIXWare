// The line printer (unit 18): 24 words of 5 characters a line, on pages.
export const PRINTER_COLUMNS = 120;

/**
 * Splits printer text into pages of lines. A form feed starts a new page; one that comes
 * with nothing printed since the last break (Program P opens with IOC 0) makes no blank page.
 */
export function splitPages(text: string): string[][] {
  const pages: string[][] = [];
  for (const chunk of text.replace(/\r\n/g, '\n').split('\f')) {
    const lines = chunk.split('\n');
    if (lines[lines.length - 1] === '') lines.pop();   // the newline that ends the last line
    if (lines.length > 0) pages.push(lines);
  }
  return pages;
}

export function renderPrinter(root: HTMLElement, text: string): void {
  const paper = root.querySelector<HTMLElement>('[data-paper]')!;
  const atEnd = paper.scrollHeight - paper.scrollTop - paper.clientHeight < 8;
  const pages = splitPages(text);
  paper.replaceChildren(
    ...pages.map((lines, i) => {
      const page = document.createElement('pre');
      page.className = 'printer-page';
      page.setAttribute('aria-label', `Page ${i + 1}`);
      page.textContent = lines.join('\n');
      return page;
    }),
  );
  paper.classList.toggle('empty', pages.length === 0);
  if (atEnd) paper.scrollTop = paper.scrollHeight;   // follow the output unless the reader scrolled up
}
