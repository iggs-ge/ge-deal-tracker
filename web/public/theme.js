// Light, dark or as the system. All colours follow `color-scheme` (src/index.css), so one attribute switches everything.
window.applyTheme = function () {
  var saved = localStorage.getItem('theme')
  var dark = saved === 'dark' || (saved !== 'light' && matchMedia('(prefers-color-scheme: dark)').matches)
  if (saved === 'dark' || saved === 'light') document.documentElement.dataset.theme = saved
  else delete document.documentElement.dataset.theme
  // Both lines, so a choice against the system wins over the line of its media.
  document.querySelectorAll('meta[name="theme-color"]').forEach(function (meta) { meta.content = dark ? '#000000' : '#f5f5f7' })
}
applyTheme()
matchMedia('(prefers-color-scheme: dark)').addEventListener('change', applyTheme)
