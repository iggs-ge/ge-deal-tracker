import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import { MOCK_OWNER, MOCK_PASSWORD } from '../dev/mockServer'
import { api } from '../src/api/client'
import { renderApp } from './renderApp'

// Server mode, off by default (docs/PLAN_0.13.md, section 11). On this PC nothing of it shows.

afterEach(() => {
  vi.restoreAllMocks()
  cleanup()
})

const signIn = async (password = MOCK_PASSWORD, user = MOCK_OWNER) => {
  const people = userEvent.setup()
  await people.type(await screen.findByLabelText('User name'), user)
  await people.type(screen.getByLabelText('Password'), password)
  await people.click(screen.getByRole('button', { name: 'Sign in' }))
  return people
}

describe('on this PC', () => {
  test('there is no sign-in, no "Signed in as" and no Sign out', async () => {
    renderApp('/settings')
    expect(await screen.findByRole('heading', { level: 1, name: 'Settings' })).toBeTruthy()
    await waitFor(() => expect(screen.getByRole('heading', { name: 'For me' })).toBeTruthy())
    expect(screen.queryByText(/Signed in as/)).toBeNull()
    expect(screen.queryByRole('button', { name: 'Sign out' })).toBeNull()
    expect(screen.queryByRole('heading', { name: 'Sign in' })).toBeNull()
  })

  test('How the app works points to the server guide, as a plain line and not a link', async () => {
    renderApp('/settings', 'full')
    const line = await screen.findByText('On a server (later)')
    expect(line.parentElement!.textContent).toContain('docs/guide/server.md')
  })

  test('"who is signed in" is never asked, so the browser logs no 404', async () => {
    const asked: string[] = []
    renderApp('/settings', 'full', (url) => void asked.push(url))
    expect(await screen.findByRole('heading', { level: 1, name: 'Settings' })).toBeTruthy()
    await waitFor(() => expect(asked).toContain('/api/status'))
    expect(asked.filter((url) => url.startsWith('/api/me'))).toEqual([])
  })
})

describe('in server mode', () => {
  test('nothing of the app shows before the sign-in', async () => {
    renderApp('/resell/books', 'full', undefined, undefined, { server: true })
    expect(await screen.findByRole('heading', { level: 1, name: 'Sign in' })).toBeTruthy()
    expect(document.title).toBe('Sign in – GE Deal Tracker')
    expect(screen.queryByRole('navigation')).toBeNull()
    const user = screen.getByLabelText('User name') as HTMLInputElement
    const password = screen.getByLabelText('Password') as HTMLInputElement
    expect([user.autocomplete, password.autocomplete, password.type]).toEqual(['username', 'current-password', 'password'])
    expect([user.required, password.required]).toEqual([true, true])
  })

  test('the menu does not show while "who is signed in" has not answered', async () => {
    let holdMe = false
    renderApp('/', 'full', undefined, (url) => holdMe && url === '/api/me', { server: true })
    holdMe = true
    await signIn()
    await waitFor(() => expect(screen.queryByRole('heading', { level: 1, name: 'Sign in' })).toBeNull())
    await new Promise((resolve) => setTimeout(resolve, 200))
    expect(screen.queryByRole('navigation')).toBeNull()
  })

  test('a wrong password says so, clears the password and keeps the user name', async () => {
    renderApp('/', 'full', undefined, undefined, { server: true })
    await signIn('not the password')
    expect((await screen.findByRole('alert')).textContent).toBe('Wrong user name or password.')
    expect((screen.getByLabelText('Password') as HTMLInputElement).value).toBe('')
    expect((screen.getByLabelText('User name') as HTMLInputElement).value).toBe(MOCK_OWNER)
    expect(screen.getByLabelText('Password').getAttribute('aria-invalid')).toBe('true')
  })

  test('the sixth try in a minute is refused', async () => {
    renderApp('/', 'full', undefined, undefined, { server: true })
    const people = await signIn('wrong 1')
    for (let i = 2; i <= 6; i++) {
      await people.type(screen.getByLabelText('Password'), `wrong ${i}`)
      await people.click(screen.getByRole('button', { name: 'Sign in' }))
    }
    await waitFor(() => expect(screen.getByRole('alert').textContent).toBe('Too many tries. Wait a minute.'))
  })

  test('after the sign-in the page opens, the sidebar names the owner, and Sign out leads back', async () => {
    const { changes } = renderApp('/settings', 'full', undefined, undefined, { server: true })
    const people = await signIn()
    expect(await screen.findByRole('heading', { level: 1, name: 'Settings' })).toBeTruthy()
    expect(changes[0]).toEqual({ method: 'POST', url: '/api/login', body: { user: MOCK_OWNER, password: MOCK_PASSWORD } })
    const as = await screen.findAllByText(`Signed in as ${MOCK_OWNER}`)
    expect(as.length).toBe(2) // the foot of the sidebar and Settings
    expect(within(screen.getByRole('complementary')).getByRole('link', { name: `Signed in as ${MOCK_OWNER}` }).getAttribute('href')).toBe('/settings#sign-in')
    await people.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Sign in' })).toBeTruthy()
    expect(changes.at(-1)).toMatchObject({ method: 'POST', url: '/api/logout' })
  })

  test('a login that runs out shows the sign-in again', async () => {
    let expired = false
    const { client } = renderApp('/', 'full', undefined, undefined, { server: true })
    await signIn()
    expect((await screen.findAllByRole('navigation', { name: 'Main' })).length).toBeGreaterThan(0)
    const fetch = globalThis.fetch
    vi.stubGlobal('fetch', async (url: string, init?: RequestInit) => (expired ? new Response(null, { status: 401 }) : fetch(url, init)))
    expired = true
    await client.invalidateQueries({ queryKey: ['/status'] })
    expect(await screen.findByRole('heading', { level: 1, name: 'Sign in' })).toBeTruthy()
  })

  test('a login that runs out while saving shows the sign-in again', async () => {
    let expired = false
    const { client } = renderApp('/', 'full', undefined, undefined, { server: true })
    await signIn()
    expect((await screen.findAllByRole('navigation', { name: 'Main' })).length).toBeGreaterThan(0)
    const fetch = globalThis.fetch
    // Only the change and "who is signed in" say 401, so no other read can bring the sign-in back.
    const out = (url: string) => expired && /\/api\/(my-list|me|status)$/.test(url)
    vi.stubGlobal('fetch', async (url: string, init?: RequestInit) => (out(url) ? new Response(null, { status: 401 }) : fetch(url, init)))
    expired = true
    await client.getMutationCache().build(client, { mutationFn: () => api.post('/my-list', {}) }).execute(undefined).catch(() => {})
    expect(await screen.findByRole('heading', { level: 1, name: 'Sign in' })).toBeTruthy()
  })
})
