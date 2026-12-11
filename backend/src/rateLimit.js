import { tooManyRequests } from './errors.js';

export function createRateLimiter({ windowMs, max, now = Date.now }) {
  const hits = new Map();
  let lastSweep = now();

  function sweep(time) {
    if (time - lastSweep < windowMs) {
      return;
    }

    lastSweep = time;

    for (const [key, entry] of hits) {
      if (time >= entry.resetAt) {
        hits.delete(key);
      }
    }
  }

  return function rateLimit(req, res, next) {
    const time = now();
    sweep(time);
    const key = req.ip || 'unknown';
    let entry = hits.get(key);

    if (!entry || time >= entry.resetAt) {
      entry = { count: 0, resetAt: time + windowMs };
      hits.set(key, entry);
    }

    entry.count += 1;
    res.setHeader('RateLimit-Limit', String(max));
    res.setHeader('RateLimit-Remaining', String(Math.max(0, max - entry.count)));

    if (entry.count > max) {
      res.setHeader('Retry-After', String(Math.ceil((entry.resetAt - time) / 1000)));
      next(tooManyRequests());
      return;
    }

    next();
  };
}
