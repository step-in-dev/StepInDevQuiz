import { PLAYER_TAG, TEST_DOCUMENT_PLACEHOLDER, TEST_DOCUMENT_SCRIPT_ID } from './constants';
import { serializeTestDocument, type TestDocument } from './document';

/**
 * Player envelope used for USB/file:// and for hosting/iframe on a teacher’s site.
 * Classic IIFE only — no type=module, no base href, no extra files.
 */
export function compilePlayerTemplate(playerScript: string, title = 'StepInDev Quiz'): string {
  const script = escapeEmbeddedScript(playerScript);

  return `<!doctype html>
<html lang="ru">
  <head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>${escapeHtml(title)}</title>
    <style>
      html, body {
        margin: 0;
        min-height: 100%;
        background: #f7f4ee;
      }
      html {
        height: 100%;
      }
      body {
        min-height: 100vh;
      }
    </style>
  </head>
  <body>
    <script type="application/json" id="${TEST_DOCUMENT_SCRIPT_ID}">${TEST_DOCUMENT_PLACEHOLDER}</script>
    <${PLAYER_TAG}></${PLAYER_TAG}>
    <script>
${script}
    </script>
  </body>
</html>
`;
}

/** One-way compile: published document in, playable HTML out. The app never reads this back. */
export function compileOfflineHtml(playerScript: string, document: TestDocument): string {
  return injectTestDocument(compilePlayerTemplate(playerScript, document.title), document);
}

export function injectTestDocument(templateHtml: string, document: TestDocument): string {
  const slot = `id="${TEST_DOCUMENT_SCRIPT_ID}">${TEST_DOCUMENT_PLACEHOLDER}</script>`;
  if (!templateHtml.includes(slot)) {
    throw new Error('В шаблоне плеера нет места для документа теста.');
  }

  // Replace only the JSON slot so a copy of the placeholder inside the IIFE is left alone.
  return templateHtml.replace(
    slot,
    `id="${TEST_DOCUMENT_SCRIPT_ID}">${serializeTestDocument(document)}</script>`,
  );
}

function escapeEmbeddedScript(playerScript: string): string {
  return playerScript.replace(/<\/script/gi, '<\\/script');
}

function escapeHtml(value: string): string {
  return value
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}
