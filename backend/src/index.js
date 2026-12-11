import { createApp } from './app.js';
import { loadConfig } from './config.js';
import { createStore } from './store/index.js';

const config = loadConfig();
const store = await createStore(config);
const app = createApp({ config, store });

const server = app.listen(config.port, () => {
  console.log(`MMO slice backend listening on port ${config.port} (storage: ${store.kind})`);
});

async function shutdown() {
  server.close();
  await store.close();
  process.exit(0);
}

process.on('SIGINT', shutdown);
process.on('SIGTERM', shutdown);
