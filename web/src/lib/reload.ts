const KEY = 'reloadedAt'
const MINUTE = 60_000

/**
 * After an update the open page asks for page files that are gone, and the server answers with index.html. Load the new app, but not again within
 * a minute: a broken build must not reload for ever. True: it reloads.
 */
export function reloadOnce(storage: Pick<Storage, 'getItem' | 'setItem'>, now: number, reload: () => void) {
  if (now - Number(storage.getItem(KEY) ?? 0) < MINUTE) return false
  storage.setItem(KEY, String(now))
  reload()
  return true
}
