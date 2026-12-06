import { useI18n } from '../i18n'
import { useTheme, type Theme } from '../lib/theme'
import { Segmented } from './forms'

export function Preferences() {
  const { t } = useI18n()
  const { theme, setTheme } = useTheme()
  return (
    <Segmented<Theme>
      label={t('prefs.theme')}
      value={theme}
      onChange={setTheme}
      options={(['system', 'light', 'dark'] as const).map((value) => ({ value, label: t(`prefs.theme.${value}`) }))}
    />
  )
}
