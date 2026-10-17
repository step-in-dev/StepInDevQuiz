import { readFileSync } from 'node:fs';
import { dirname, isAbsolute, resolve } from 'node:path';
import type { Plugin } from 'vite';
import { defineConfig } from 'vitest/config';

const virtualPrefix = '\0css-as-text:';

/**
 * Vitest/Vite treat `.css` imports as empty (or inject styles) by default.
 * Rewrite them to a virtual module that exports the file contents as a string,
 * matching esbuild `loader: { '.css': 'text' }` for the IIFE build.
 *
 * The virtual id must not end in `.css`, or Vite's CSS pipeline empties the export.
 */
function cssAsText(): Plugin {
  return {
    name: 'css-as-text',
    enforce: 'pre',
    resolveId(source, importer) {
      const bare = source.replace(/\?.*$/, '');
      if (!bare.endsWith('.css')) {
        return null;
      }

      const file = isAbsolute(bare)
        ? bare
        : resolve(importer ? dirname(importer) : process.cwd(), bare);
      return `${virtualPrefix}${file}.as-text`;
    },
    load(id) {
      if (!id.startsWith(virtualPrefix) || !id.endsWith('.as-text')) {
        return null;
      }

      const file = id.slice(virtualPrefix.length, -'.as-text'.length);
      return `export default ${JSON.stringify(readFileSync(file, 'utf8'))};`;
    },
  };
}

export default defineConfig({
  plugins: [cssAsText()],
  test: {
    environment: 'jsdom',
  },
});
