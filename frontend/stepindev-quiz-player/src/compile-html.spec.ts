import { describe, expect, it } from 'vitest';
import sampleJson from '../fixtures/sample-document.json';
import { compileOfflineHtml, compilePlayerTemplate, injectTestDocument } from './compile-html';
import { PLAYER_TAG, TEST_DOCUMENT_PLACEHOLDER } from './constants';
import { parseTestDocument, serializeTestDocument, type TestDocument } from './document';

const sample = parseTestDocument(sampleJson);

describe('test document', () => {
  it('round-trips the sample fixture', () => {
    const parsed = parseTestDocument(JSON.parse(serializeTestDocument(sample)));
    expect(parsed).toEqual(sample);
  });

  it('rejects an unknown format version', () => {
    expect(() => parseTestDocument({ ...sample, formatVersion: 2 })).toThrow(/formatVersion/);
  });
});

describe('offline HTML compile', () => {
  const html = compileOfflineHtml('(function(){console.log("player")})();', sample);

  it('uses a classic script instead of type=module', () => {
    expect(html).not.toMatch(/type=["']module["']/);
    expect(html).toMatch(/<script>\s*\(function\(\)/);
  });

  it('does not set a site-root base href', () => {
    expect(html).not.toMatch(/<base\b/i);
  });

  it('fills the page with the player background color', () => {
    expect(html).toMatch(/html,\s*body\s*\{[^}]*background:\s*#f3f6f9/);
  });

  it('mounts the custom element and embeds JSON', () => {
    expect(html).toContain(`<${PLAYER_TAG}>`);
    expect(html).toContain('type="application/json"');
    expect(html).toContain(sample.id);
    expect(html).not.toContain(TEST_DOCUMENT_PLACEHOLDER);
  });

  it('keeps the placeholder in the reusable template', () => {
    const template = compilePlayerTemplate('console.log(1)');
    expect(template).toContain(TEST_DOCUMENT_PLACEHOLDER);
    const injected = injectTestDocument(template, sample);
    expect(injected).toContain(sample.title);
  });

  it('escapes HTML in the document title', () => {
    const tricky: TestDocument = { ...sample, title: 'A <quiz> & "more"' };
    expect(compileOfflineHtml('void 0', tricky)).toContain('A &lt;quiz&gt; &amp; &quot;more&quot;');
  });

  it('does not rewrite a placeholder string inside the player script', () => {
    const html = compileOfflineHtml(`const marker = "${TEST_DOCUMENT_PLACEHOLDER}";`, sample);
    expect(html).toContain(`const marker = "${TEST_DOCUMENT_PLACEHOLDER}";`);
    expect(html).toContain(`"id":"${sample.id}"`);
  });
});
