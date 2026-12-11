import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, test, vi } from 'vitest'
import type { ShopSettings, TelegramDto } from '../src/api/types'
import { canSendDrops } from '../src/components/Phone'
import { renderApp } from './renderApp'

// Messages on the phone through Telegram (docs/PLAN_0.13.md, section 7.4).

const card = async () => within(await screen.findByRole('region', { name: 'Messages on your phone (Telegram)' }))
const TOKEN = '123456789:AAHk3xY_s9-Lq2Wm8Rt5Vb7Nc1Zd4Pf6Gj0'
const fresh = (answer: unknown) => Object.assign(answer as TelegramDto, { tokenSet: false, botName: null, chatLinked: false, kinds: [], heldToday: 0, onSince: null, lastSent: null })

afterEach(() => {
  vi.restoreAllMocks()
  cleanup()
})

describe('messages on the phone', () => {
  test('a new owner sees four steps; nothing can be switched before the chat is linked', async () => {
    renderApp('/settings#phone', 'empty')
    const phone = await card()
    for (const step of ['Make your bot', 'Paste the token', 'Link my chat', 'What to send']) expect(await phone.findByText(step, { selector: 'summary span' })).toBeTruthy()
    expect(phone.getByRole('link', { name: /How to make a bot/ }).getAttribute('href')).toBe('https://core.telegram.org/bots/features#creating-a-new-bot')
    const drops = phone.getByRole('switch', { name: 'Price drops of My list and saved searches' })
    expect((drops as HTMLButtonElement).disabled).toBe(true)
    for (const name of ['Good prices and new chances', 'Sites that stopped', 'The money brief', 'Hold or sell']) expect((phone.getByRole('switch', { name }) as HTMLButtonElement).disabled).toBe(true)
    expect(phone.getByText('Link your chat first.')).toBeTruthy()
    expect((phone.getByRole('button', { name: 'Link my chat' }) as HTMLButtonElement).disabled).toBe(true)
    expect(phone.getByText('No saved searches yet')).toBeTruthy()
    expect(phone.queryByRole('button', { name: 'Remove Telegram' })).toBeNull()
  })

  test('the token is typed in a password field and never shown again', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings#phone', 'empty')
    const phone = await card()
    const field = (await phone.findByLabelText('Bot token')) as HTMLInputElement
    expect(field.type).toBe('password')
    expect(field.getAttribute('autocomplete')).toBe('off')
    await user.type(field, TOKEN)
    await user.click(phone.getByRole('button', { name: 'Check and save' }))
    expect(await phone.findByText('Token works: @giorgi_deals_bot')).toBeTruthy()
    expect(changes).toEqual([{ method: 'PUT', url: '/api/telegram/token', body: { token: TOKEN } }])
    expect(field.value).toBe('')
    expect(document.body.innerHTML).not.toContain(TOKEN)
    expect(document.body.innerHTML).not.toContain(TOKEN.split(':')[1])
    // Linking sends no token: the server has it.
    await user.click(await phone.findByRole('button', { name: 'Link my chat' }))
    await waitFor(() => expect(changes).toHaveLength(2))
    expect(JSON.stringify(changes.slice(1))).not.toContain(TOKEN.split(':')[1])
    expect(phone.getByText(/OneDrive folder, so it goes to the cloud too/)).toBeTruthy()
  })

  test.each([
    ['12345', 'This does not look like a bot token. It is digits, a colon, then letters and digits.'],
    ['123456789:AAHbadxY_s9-Lq2Wm8Rt5Vb7Nc1Zd4Pf6Gj0', 'Telegram refused this token. Copy it again from @BotFather.'],
    ['123456789:AAHofflineY_s9-Lq2Wm8Rt5Vb7Nc1Zd4Pf6', 'Telegram could not be reached. Nothing was saved. Try again.'],
  ])('a token %s is not saved and it says why', async (token, text) => {
    const user = userEvent.setup()
    renderApp('/settings#phone', 'empty')
    const phone = await card()
    await user.type(await phone.findByLabelText('Bot token'), token)
    await user.click(phone.getByRole('button', { name: 'Check and save' }))
    expect(await phone.findByText(text)).toBeTruthy()
    expect(phone.queryByText(/Token works/)).toBeNull()
  })

  test('linking shows the link and counts down from 5:00', async () => {
    const user = userEvent.setup()
    renderApp('/settings#phone', 'full', (url, answer) => void (url === '/api/telegram' && Object.assign(answer as TelegramDto, { chatLinked: false, kinds: [] })))
    const phone = await card()
    await user.click(await phone.findByRole('button', { name: 'Link my chat' }))
    expect(await phone.findByText('Waiting… (5:00 left)')).toBeTruthy()
    expect(phone.getByRole('link', { name: /t\.me\/giorgi_deals_bot\?start=/ }).getAttribute('href')).toMatch(/^https:\/\/t\.me\/giorgi_deals_bot\?start=[A-Z0-9]{16}$/)
  })

  test.each([
    ['linked', 'Linked. We keep only the chat number, not your name.'],
    ['expired', 'The code was not seen in 5 minutes. Try again.'],
    ['webhook', 'This bot sends its updates to another program (a webhook).'],
  ])('after the wait: %s', async (state, text) => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings#phone', 'full', (url, answer) => {
      if (url === '/api/telegram') Object.assign(answer as TelegramDto, { chatLinked: false, kinds: [] })
      if (url === '/api/telegram/link') Object.assign(answer as object, { state })
    })
    const phone = await card()
    await user.click(await phone.findByRole('button', { name: 'Link my chat' }))
    expect(await phone.findByText(text)).toBeTruthy()
    if (state !== 'webhook') return
    await user.click(phone.getByRole('button', { name: 'Switch it to this app' }))
    await waitFor(() => expect(changes.map((x) => x.url)).toContain('/api/telegram/webhook-off'))
  })

  test('linking tells the rest of the app at once: the Alerts row says Telegram is connected', async () => {
    const user = userEvent.setup()
    let looks = 0
    renderApp('/settings#phone', 'full', (url, answer) => {
      if (url === '/api/telegram') Object.assign(answer as TelegramDto, { chatLinked: looks > 1, kinds: [] })
      if (url === '/api/status') Object.assign(answer as object, { telegramConnected: looks > 1 })
      if (url === '/api/telegram/link') Object.assign(answer as object, { state: ++looks > 1 ? 'linked' : 'waiting' })
    })
    const phone = await card()
    expect(await screen.findByText('Telegram is not connected')).toBeTruthy()
    await user.click(await phone.findByRole('button', { name: 'Link my chat' }))
    expect(await phone.findByText('Linked. We keep only the chat number, not your name.')).toBeTruthy()
    expect(await screen.findByText('Telegram is connected')).toBeTruthy()
  })

  test('once linked, step 3 folds to Done and the kinds and the test can be used at once', async () => {
    const user = userEvent.setup()
    // The phone answers after the first look, long after the click.
    let looks = 0
    renderApp('/settings#phone', 'full', (url, answer) => {
      if (url === '/api/telegram') Object.assign(answer as TelegramDto, { chatLinked: looks > 1, kinds: [] })
      if (url === '/api/telegram/link') Object.assign(answer as object, { state: ++looks > 1 ? 'linked' : 'waiting' })
    })
    const phone = await card()
    await user.click(await phone.findByRole('button', { name: 'Link my chat' }))
    expect(await phone.findByText('Linked. We keep only the chat number, not your name.')).toBeTruthy()
    await waitFor(() => expect((phone.getByRole('switch', { name: 'Price drops of My list and saved searches' }) as HTMLButtonElement).disabled).toBe(false))
    expect((phone.getByRole('button', { name: 'Send a test message' }) as HTMLButtonElement).disabled).toBe(false)
    expect(Array.from(document.querySelectorAll('#phone details')).map((x) => (x as HTMLDetailsElement).open)).toEqual([false, false, false, true])
  })

  test('after Remove Telegram, step 3 does not say a code ran out', async () => {
    const user = userEvent.setup()
    let removed = false
    const { changes } = renderApp('/settings#phone', 'full', (url, answer) => {
      if (url === '/api/telegram' && !removed) Object.assign(answer as TelegramDto, { chatLinked: false, kinds: [] })
      if (url === '/api/telegram/link' && !removed) Object.assign(answer as object, { state: 'linked' })
    })
    const phone = await card()
    await user.click(await phone.findByRole('button', { name: 'Link my chat' }))
    expect(await phone.findByText('Linked. We keep only the chat number, not your name.')).toBeTruthy()
    removed = true
    await user.click(phone.getByRole('button', { name: 'Remove Telegram' }))
    await user.click(within(await screen.findByRole('dialog')).getByRole('button', { name: 'Remove Telegram' }))
    await waitFor(() => expect(changes.map((x) => x.method)).toContain('DELETE'))
    await waitFor(() => expect((phone.getByRole('button', { name: 'Link my chat' }) as HTMLButtonElement).disabled).toBe(true))
    expect(phone.queryByText('The code was not seen in 5 minutes. Try again.')).toBeNull()
    expect(phone.queryByText('Linked. We keep only the chat number, not your name.')).toBeNull()
  })

  test('the first switch says which saved searches can send price drops; a search over many kinds can', async () => {
    renderApp('/settings#phone')
    const phone = await card()
    expect(await phone.findByText('Price drops of My list and saved searches')).toBeTruthy()
    expect(await phone.findByText('Saved searches: 5 can send price drops, 1 cannot. Only searches and kind lists of shop goods send them, with no condition or detail chosen.')).toBeTruthy()
    expect(phone.queryByText(/many kinds/)).toBeNull()
    expect(canSendDrops('/shops/find?kind=game-consoles|phones&max=2000')).toBe(true)
    expect(canSendDrops('/shops/kind/milk?max=3')).toBe(true)
    expect(canSendDrops('/products?c=cars')).toBe(false)
    expect(canSendDrops('/shops/products/1')).toBe(false)
    // As SavedSearchDrops.QueryOf: a condition or a fact is a filter of the Find page that the drops cannot follow.
    expect(canSendDrops('/shops/find?kind=phones&condition=used&f.storage=256')).toBe(false)
    expect(canSendDrops('/shops/find?q=iphone&condition=used')).toBe(false)
    expect(canSendDrops('/shops/kind/phones?f.storage=256')).toBe(false)
  })

  test('a saved list of offers cannot send drops, and the card says what can', async () => {
    renderApp('/settings#phone', 'full', (url, answer) => void (url === '/api/shops/settings' && ((answer as ShopSettings).savedSearches = [{ name: 'Offers', path: '/shops/offers?offers=1' }])))
    const phone = await card()
    expect(await phone.findByText('Saved searches: 0 can send price drops, 1 cannot. Only searches and kind lists of shop goods send them, with no condition or detail chosen.')).toBeTruthy()
    expect(canSendDrops('/shops/offers?offers=1')).toBe(false)
    expect(canSendDrops('/shops/new-year/gifts')).toBe(false)
  })

  test('every saved search a shop list: no "cannot"', async () => {
    renderApp('/settings#phone', 'full', (url, answer) => void (url === '/api/shops/settings' && ((answer as ShopSettings).savedSearches = [{ name: 'Milk', path: '/shops/kind/milk' }])))
    const phone = await card()
    expect(await phone.findByText('Saved searches: 1 can send price drops.')).toBeTruthy()
  })

  test('when linked, the steps before are folded and the kinds are saved with the limit', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings#phone')
    const phone = await card()
    expect(await phone.findByText('Done · @giorgi_deals_bot')).toBeTruthy()
    const open = Array.from(document.querySelectorAll('#phone details')).map((x) => (x as HTMLDetailsElement).open)
    expect(open).toEqual([false, false, false, true])
    expect(phone.getByText('Not sent today because of the limit: 7. They are in the app.')).toBeTruthy()
    expect(phone.getByText(/One message a day at 09:00/)).toBeTruthy()
    await user.click(phone.getByRole('switch', { name: 'Good prices and new chances' }))
    await waitFor(() => expect(changes.at(-1)).toEqual({ method: 'PUT', url: '/api/telegram/kinds', body: { kinds: ['drops', 'chances', 'sites'], perDay: 20 } }))
    await user.click(phone.getByRole('radio', { name: '50' }))
    await waitFor(() => expect(changes.at(-1)!.body).toEqual({ kinds: ['drops', 'chances', 'sites'], perDay: 50 }))
    expect(phone.getByText(/never seller data, your buying prices, break-even, profit/)).toBeTruthy()
  })

  test('a test message says it was sent', async () => {
    const user = userEvent.setup()
    renderApp('/settings#phone')
    const phone = await card()
    await user.click(await phone.findByRole('button', { name: 'Send a test message' }))
    expect(await phone.findByText('Sent. Look at your phone.')).toBeTruthy()
  })

  test('remove asks once, and says how to stop the bot for good', async () => {
    const user = userEvent.setup()
    const { changes } = renderApp('/settings#phone')
    const phone = await card()
    await user.click(await phone.findByRole('button', { name: 'Remove Telegram' }))
    const dialog = within(await screen.findByRole('dialog'))
    expect(dialog.getByText(/use \/revoke or \/token in @BotFather/)).toBeTruthy()
    expect(changes).toEqual([])
    await user.click(dialog.getByRole('button', { name: 'Remove Telegram' }))
    await waitFor(() => expect(changes).toEqual([{ method: 'DELETE', url: '/api/telegram', body: undefined }]))
    expect(await screen.findByText('Telegram removed')).toBeTruthy()
  })

  test('a token in the old place is named', async () => {
    renderApp('/settings#phone', 'full', (url, answer) => void (url === '/api/telegram' && Object.assign(answer as TelegramDto, { oldPlaceSet: true })))
    const phone = await card()
    expect(await phone.findByText("There is also a token in the part 'Telegram' of the secrets file. Remove it there by hand.")).toBeTruthy()
  })

  test('on a copy every button says it works only in the real app', async () => {
    renderApp('/settings#phone', 'full', (url, answer) => void (url === '/api/telegram' && Object.assign(fresh(answer), { tokenSet: true, botName: 'giorgi_deals_bot', isCopy: true })))
    const phone = await card()
    const note = await phone.findByText('Only in the real app on port 5080.')
    for (const name of ['Check and save', 'Link my chat', 'Remove Telegram']) {
      const button = phone.getByRole('button', { name }) as HTMLButtonElement
      expect(button.disabled).toBe(true)
      expect(button.getAttribute('aria-describedby')).toBe(note.closest('[id]')!.id)
    }
  })

  test('the Alerts page sends the owner to the steps', async () => {
    renderApp('/settings/alerts', 'empty')
    const link = await screen.findByRole('link', { name: 'Set it up in Settings' })
    expect(link.getAttribute('href')).toBe('/settings#phone')
    expect(screen.queryByText(/Restart GE Deal Tracker/)).toBeNull()
  })
})

/** Save search on a kind with a brand, with Telegram as given. */
const saveSearchWith = async (telegram: Partial<TelegramDto>) => {
  const user = userEvent.setup()
  renderApp('/shops/kind/milk?brand=Alazani', 'full', (url, answer) => {
    if (url === '/api/telegram') Object.assign(answer as TelegramDto, telegram)
    if (url === '/api/status') Object.assign(answer as object, { telegramConnected: telegram.tokenSet !== false && telegram.chatLinked !== false })
  })
  await user.click(await within(screen.getByRole('main')).findByRole('button', { name: 'Save search' }))
  return within(await screen.findByRole('dialog', { name: 'Save search' }))
}

describe('whether a "Tell me when" reaches the phone', () => {
  test('with Price drops on, it says so', async () => {
    const dialog = await saveSearchWith({ tokenSet: true, chatLinked: true, kinds: ['drops'] })
    expect(await dialog.findByText('Also sent to your phone.')).toBeTruthy()
  })

  test('with Price drops off, it says it is not sent and links to the switch', async () => {
    const dialog = await saveSearchWith({ tokenSet: true, chatLinked: true, kinds: ['brief'] })
    expect(await dialog.findByText(/Not sent to your phone: Price drops is off\./)).toBeTruthy()
    expect(dialog.getByRole('link', { name: 'Switch it on' }).getAttribute('href')).toBe('/settings#phone')
  })

  test('without Telegram, the link goes straight to the phone card', async () => {
    const dialog = await saveSearchWith({ tokenSet: false, chatLinked: false, kinds: [] })
    expect((await dialog.findByRole('link', { name: 'Connect Telegram' })).getAttribute('href')).toBe('/settings#phone')
  })
})
