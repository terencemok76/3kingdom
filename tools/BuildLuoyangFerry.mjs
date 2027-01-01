// Keep the single-map authoring command on the current BF13B layout.
process.argv.push('--ferry-only');
await import('./BuildNorthernFields.mjs');
