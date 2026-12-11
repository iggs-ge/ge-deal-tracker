import { useEffect, useId, useState, type FormEvent } from 'react'
import { ApiError } from '../api/client'
import { useSignIn } from '../api/hooks'
import { inputClass } from '../components/forms'
import { Preferences } from '../components/Preferences'
import { ActionError, Button, Card } from '../components/ui'
import { useI18n } from '../i18n'

/**
 * Server mode only (docs/PLAN_0.13.md, section 11.1): the owner signs in. On this PC it never shows, because there is no login. One card on the canvas,
 * no menu: nothing of the app can be seen before the sign-in.
 */
export function SignInPage() {
  const { t } = useI18n()
  const signIn = useSignIn()
  const [user, setUser] = useState('')
  const [password, setPassword] = useState('')
  const userId = useId()
  const passwordId = useId()
  const errorId = useId()

  useEffect(() => {
    document.title = `${t('signIn.title')} – GE Deal Tracker`
  }, [t])

  const submit = (event: FormEvent) => {
    event.preventDefault()
    signIn.mutate({ user: user.trim(), password }, { onError: () => setPassword('') })
  }
  const status = signIn.error instanceof ApiError ? signIn.error.status : null
  const failed = signIn.isError
  const message = status === 401 ? t('signIn.wrong') : status === 429 ? t('signIn.tooMany') : null

  return (
    <main id="main" className="grid min-h-dvh place-items-center px-4 py-10">
      <div className="w-full max-w-sm">
        <p className="mb-6 text-center font-semibold">GE Deal Tracker</p>
        <Card>
          <h1 className="text-title font-semibold">{t('signIn.title')}</h1>
          <p className="mt-1.5 text-muted">{t('signIn.lead')}</p>
          <form className="mt-6 space-y-4" onSubmit={submit}>
            <div>
              <label htmlFor={userId} className="mb-1 block text-sm font-medium">
                {t('signIn.user')}
              </label>
              <input
                id={userId}
                name="username"
                autoComplete="username"
                autoCapitalize="none"
                spellCheck={false}
                required
                maxLength={64}
                value={user}
                onChange={(e) => setUser(e.target.value)}
                aria-invalid={status === 401 || undefined}
                aria-describedby={failed ? errorId : undefined}
                className={inputClass}
              />
            </div>
            <div>
              <label htmlFor={passwordId} className="mb-1 block text-sm font-medium">
                {t('signIn.password')}
              </label>
              <input
                id={passwordId}
                name="password"
                type="password"
                autoComplete="current-password"
                required
                maxLength={200}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                aria-invalid={status === 401 || undefined}
                aria-describedby={failed ? errorId : undefined}
                className={inputClass}
              />
            </div>
            {failed && (
              <div id={errorId}>
                {message ? (
                  <p role="alert" className="text-sm text-bad">
                    {message}
                  </p>
                ) : (
                  <ActionError error={signIn.error} />
                )}
              </div>
            )}
            <Button type="submit" kind="primary" busy={signIn.isPending} className="w-full max-lg:min-h-11">
              {signIn.isPending ? t('signIn.busy') : t('signIn.button')}
            </Button>
          </form>
        </Card>
        <div className="mt-6 flex justify-center">
          <Preferences />
        </div>
      </div>
    </main>
  )
}
