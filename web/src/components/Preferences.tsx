import { useI18n, type Lang } from '../i18n'
import { useTheme, type Theme } from '../lib/theme'
import { Segmented } from './forms'

export function Preferences() {
  const { t, lang, setLang } = useI18n()
  const { theme, setTheme } = useTheme()
  return (
    <div className="flex flex-col items-start gap-2">
      <Segmented<Lang>
        label={t('prefs.language')}
        value={lang}
        onChange={setLang}
        options={[
          { value: 'ka', label: 'ქართული' },
          { value: 'en', label: 'English' },
        ]}
      />
      <Segmented<Theme>
        label={t('prefs.theme')}
        value={theme}
        onChange={setTheme}
        options={(['system', 'light', 'dark'] as const).map((value) => ({ value, label: t(`prefs.theme.${value}`) }))}
      />
    </div>
  )
}
