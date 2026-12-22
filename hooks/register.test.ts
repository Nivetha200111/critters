import { expect, test } from 'claude-code/testing'

const LIMITS = [
  { kind: 'five_hour', percentUsed: 16.4, resetsAt: '2026-01-01T10:00:00Z' },
  { kind: 'seven_day', percentUsed: 41 },
]

for (const [name, isThere, rateLimits, writes] of [
  ['limits reach the clock', true, LIMITS, 1],
  ['nothing is written before the critters were ever started', false, LIMITS, 0],
  ['nothing is written without a reading', true, [], 0],
] as const) {
  test(name, async ($, on) => {
    const written: { path: string; data: unknown }[] = []
    on('env.get', () => ({ value: 'C:/Users/someone' }))
    on('fs.exists', () => ({ value: isThere }))
    on('fs.write', (_, e) => {
      written.push({ path: e.path, data: e.text })
      return { value: undefined }
    })
    on('session.measure', () => ({ changed: [] }) as never)

    await $.session.measure({ context: { windowTokens: 200000 }, rateLimits: [...rateLimits] } as never)

    expect(written.length).toBe(writes)
    if (writes === 0) return
    expect(written[0]!.path.replaceAll('\\', '/')).toBe('C:/Users/someone/.critters/usage.json')
    const { limits } = JSON.parse(String(written[0]!.data))
    expect(limits[0].percent).toBe(16.4)
    expect(limits[0].resets_at).toBe('2026-01-01T10:00:00Z')
    expect(limits[1].kind).toBe('seven_day')
  })
}
