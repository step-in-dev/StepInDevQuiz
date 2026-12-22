const SVG_NS = 'http://www.w3.org/2000/svg';

// Fluent UI System Icons (regular): keyboard_24_regular
const KEYBOARD_ICON_PATH =
  'M3.75 5.5A2.25 2.25 0 0 0 1.5 7.75v8.5a2.25 2.25 0 0 0 2.25 2.25h16.5a2.25 2.25 0 0 0 2.25-2.25v-8.5a2.25 2.25 0 0 0-2.25-2.25H3.75ZM3 7.75A.75.75 0 0 1 3.75 7h16.5a.75.75 0 0 1 .75.75v8.5a.75.75 0 0 1-.75.75H3.75a.75.75 0 0 1-.75-.75v-8.5ZM5.75 9a1 1 0 1 0 0 2 1 1 0 0 0 0-2Zm3.125 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2ZM12 9a1 1 0 1 0 0 2 1 1 0 0 0 0-2Zm3.125 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2Zm3.125 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2ZM7.25 12.25a1 1 0 1 0 0 2 1 1 0 0 0 0-2ZM10.5 12.25a1 1 0 1 0 0 2 1 1 0 0 0 0-2Zm3 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2Zm3.25 0a1 1 0 1 0 0 2 1 1 0 0 0 0-2ZM7.25 15a.75.75 0 0 0 0 1.5h9.5a.75.75 0 0 0 0-1.5h-9.5Z';

// Open palm silhouette matching the 24x24 regular keyboard icon line weight
const HAND_ICON_PATH =
  'M7.2 20.5C6 18.8 5.2 16.9 4.8 14.9L4.1 9.8C4 8.7 5.5 8.5 5.8 9.6L6.8 13L6.6 6.2C6.6 5 8.4 5 8.5 6.2L8.9 11.4L9.2 4.3C9.3 3 11.2 3 11.3 4.3L11.5 11.2L12.3 5.5C12.5 4.3 14.3 4.5 14.2 5.7L13.8 13.1L16.3 10.6C17.2 9.7 18.6 11 17.6 12L14.5 16.4C13.7 17.9 13 19.2 12.6 20.5Z';

function createBaseSvg(ownerDocument: Document): SVGSVGElement {
  const svg = ownerDocument.createElementNS(SVG_NS, 'svg');
  svg.setAttribute('viewBox', '0 0 24 24');
  svg.setAttribute('width', '20');
  svg.setAttribute('height', '20');
  svg.setAttribute('aria-hidden', 'true');
  return svg;
}

export function createKeyboardIcon(ownerDocument: Document): SVGSVGElement {
  const svg = createBaseSvg(ownerDocument);
  svg.setAttribute('fill', 'currentColor');
  const path = ownerDocument.createElementNS(SVG_NS, 'path');
  path.setAttribute('d', KEYBOARD_ICON_PATH);
  svg.append(path);
  return svg;
}

export function createHandsIcon(ownerDocument: Document): SVGSVGElement {
  const svg = createBaseSvg(ownerDocument);
  svg.setAttribute('fill', 'none');
  svg.setAttribute('stroke', 'currentColor');
  svg.setAttribute('stroke-width', '1.6');
  svg.setAttribute('stroke-linecap', 'round');
  svg.setAttribute('stroke-linejoin', 'round');
  const path = ownerDocument.createElementNS(SVG_NS, 'path');
  path.setAttribute('d', HAND_ICON_PATH);
  svg.append(path);
  return svg;
}
