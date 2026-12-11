import { createMemoryStore } from './memoryStore.js';

export async function createStore(config) {
  if (config.storage === 'mongo') {
    const { createMongoStore } = await import('./mongoStore.js');
    return createMongoStore(config.mongoUrl);
  }

  if (config.storage !== 'memory') {
    throw new Error(`Unknown STORAGE "${config.storage}". Use "memory" or "mongo".`);
  }

  return createMemoryStore();
}
