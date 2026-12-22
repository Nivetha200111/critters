// Passes Claude's plan limits on to the clock critter. Claude hands every plugin these percentages after each
// reply, so this costs nothing. They go into one small file on this PC and nowhere else.
import type { Register } from 'claude-code'

export const register: Register = on => {
  on('session.measure', async ($, e, next) => {
    const result = await next(e)
    if (e.rateLimits.length === 0) return result
    try {
      const home = await $.env.get('USERPROFILE')
      // The folder is there once the critters have been started; nobody else needs the file.
      if (home && (await $.fs.exists(`${home}/.critters`))) {
        const limits = e.rateLimits.map(l => ({ kind: l.kind, percent: l.percentUsed, resets_at: l.resetsAt }))
        await $.fs.write(`${home}/.critters/usage.json`, JSON.stringify({ at: Date.now(), limits }))
      }
    } catch {
      // The clock then shows slightly older numbers.
    }
    return result
  })
}
