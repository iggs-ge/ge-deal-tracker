import type { ReactNode } from 'react'

// One drawing style: 24 px grid, 1.7 px rounded lines, no fills.
const paths = {
  home: <path d="M4 11 12 4l8 7M6 9.5V19a1 1 0 0 0 1 1h10a1 1 0 0 0 1-1V9.5M10 20v-5.5h4V20" />,
  list: <path d="M9.5 6.5H20M9.5 12H20M9.5 17.5H20M4 6.5l1.2 1.2L7.3 5.5M4 12l1.2 1.2L7.3 11M4 17.5l1.2 1.2 2.1-2.2" />,
  // kinds of things in shops
  food: <path d="M9 3.5h6M10 3.5v4L7.5 11v8.5a1 1 0 0 0 1 1h7a1 1 0 0 0 1-1V11L14 7.5v-4M7.5 13h9v4h-9" />,
  household: <path d="M9 10.5V8h5v2.5M9 8V4.5h6l2 2.5M14 5v3M9 10.5c-2 1-2.5 2.5-2.5 4.5v4.5a1 1 0 0 0 1 1h8a1 1 0 0 0 1-1V15c0-2-.5-3.5-2.5-4.5H9Z" />,
  used: <path d="M5 11.5a7 7 0 0 1 12.2-4L19 9.5M19 5v4.5h-4.5M19 12.5a7 7 0 0 1-12.2 4L5 14.5M5 19v-4.5h4.5" />,
  'new-year': <path d="M12 3.5 7.5 9H10l-4 4.5h3L5 18h14l-4-4.5h3L14 9h2.5L12 3.5ZM12 18v2.5" />,
  presents: <path d="M4.5 8.5h15v4h-15zM6 12.5V20h12v-7.5M12 8.5V20M12 8.5c-2 0-4.5-.7-4.5-2.7S10.5 3.5 12 8.5c1.5-5 4.5-4.7 4.5-2.7S14 8.5 12 8.5Z" />,
  books: <path d="M12 6.5C10 5 7 4.5 4 5v13.5c3-.5 6 0 8 1.5 2-1.5 5-2 8-1.5V5c-3-.5-6 0-8 1.5ZM12 6.5V20" />,
  tech: <path d="M4.5 5.5h15a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1h-15a1 1 0 0 1-1-1v-9a1 1 0 0 1 1-1ZM8.5 20h7M12 16.5V20" />,
  track: <path d="M4 7.5h4.5v5h5V9h6M16.5 6l3.5 3-3.5 3M4 18.5h16" />,
  up: <path d="m5 14.5 7-7 7 7" />,
  down: <path d="m5 9.5 7 7 7-7" />,
  deals: (
    <>
      <path d="M3.5 12.3V5a1.5 1.5 0 0 1 1.5-1.5h7.3a2 2 0 0 1 1.4.6l6.2 6.2a2 2 0 0 1 0 2.8l-6.8 6.8a2 2 0 0 1-2.8 0l-6.2-6.2a2 2 0 0 1-.6-1.4Z" />
      <circle cx="8.3" cy="8.3" r="1.2" />
    </>
  ),
  market: <path d="M4 4v14.5A1.5 1.5 0 0 0 5.5 20H20M7.5 14.5l4-4.5 3 2.5 5-6" />,
  dashboards: <path d="M5 4h4.5a1 1 0 0 1 1 1v6.5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1ZM14.5 4H19a1 1 0 0 1 1 1v3a1 1 0 0 1-1 1h-4.5a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1ZM14.5 12H19a1 1 0 0 1 1 1v6a1 1 0 0 1-1 1h-4.5a1 1 0 0 1-1-1v-6a1 1 0 0 1 1-1ZM5 15.5h4.5a1 1 0 0 1 1 1V19a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1v-2.5a1 1 0 0 1 1-1Z" />,
  resell: <path d="M3.5 17.5 9 12l3.5 3.5 7-7.5M14.5 8h5v5" />,
  search: (
    <>
      <circle cx="11" cy="11" r="6.5" />
      <path d="m16 16 4.5 4.5" />
    </>
  ),
  scale: <path d="M12 4v16M8 20h8M5 7.5l7-1.5 7 1.5M5 7.5 2.5 14a2.6 2.6 0 0 0 5 0L5 7.5ZM19 7.5 16.5 14a2.6 2.6 0 0 0 5 0L19 7.5Z" />,
  bag: <path d="M5.5 8.5h13l1 11a1 1 0 0 1-1 1h-13a1 1 0 0 1-1-1l1-11ZM8.5 11V7.5a3.5 3.5 0 0 1 7 0V11" />,
  settings: (
    <>
      {/* A gear: the sign of Settings, not of a filter (docs/PLAN_0.12.md, section 5.1). */}
      <path d="M10.4 5.2 10.7 2.9h2.6l.3 2.3 2.1.9 1.8-1.4 1.8 1.8-1.4 1.8.9 2.1 2.3.3v2.6l-2.3.3-.9 2.1 1.4 1.8-1.8 1.8-1.8-1.4-2.1.9-.3 2.3h-2.6l-.3-2.3-2.1-.9-1.8 1.4-1.8-1.8 1.4-1.8-.9-2.1-2.3-.3v-2.6l2.3-.3.9-2.1-1.4-1.8 1.8-1.8 1.8 1.4 2.1-.9Z" />
      <circle cx="12" cy="12" r="3" />
    </>
  ),
  info: (
    <>
      <circle cx="12" cy="12" r="8.5" />
      <path d="M12 11v5M12 8h.01" />
    </>
  ),
  bell: <path d="M6 10a6 6 0 1 1 12 0c0 5 2 6.5 2 6.5H4S6 15 6 10ZM10 20a2.2 2.2 0 0 0 4 0" />,
  forward: <path d="m9.5 5 7 7-7 7" />,
  // what people buy and sell, one per place of the category tree
  vehicles: (
    <>
      <path d="M3.5 16v-3.5l2-1 1.7-4a1.5 1.5 0 0 1 1.4-1h6.8a1.5 1.5 0 0 1 1.4 1l1.7 4 2 1V16a1 1 0 0 1-1 1h-15a1 1 0 0 1-1-1ZM5.5 11.5h13" />
      <circle cx="7.5" cy="17" r="1.8" />
      <circle cx="16.5" cy="17" r="1.8" />
    </>
  ),
  'wheels-parts': (
    <>
      <circle cx="12" cy="12" r="8.5" />
      <circle cx="12" cy="12" r="4.5" />
      <path d="M12 7.5v3M12 13.5v3M7.5 12h3M13.5 12h3" />
    </>
  ),
  'real-estate': <path d="M5 20.5V5a1 1 0 0 1 1-1h8a1 1 0 0 1 1 1v15.5M15 10h3a1 1 0 0 1 1 1v9.5M3 20.5h18M8.5 8h3M8.5 12h3M8.5 16h3" />,
  'phones-tablets': <path d="M8 3h8a1.5 1.5 0 0 1 1.5 1.5v15A1.5 1.5 0 0 1 16 21H8a1.5 1.5 0 0 1-1.5-1.5v-15A1.5 1.5 0 0 1 8 3ZM10.5 18h3" />,
  computers: <path d="M6 5h12a1 1 0 0 1 1 1v9H5V6a1 1 0 0 1 1-1ZM3 18.5h18L19 15H5l-2 3.5Z" />,
  electronics: <path d="M4.5 5.5h15a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1h-15a1 1 0 0 1-1-1v-9a1 1 0 0 1 1-1ZM8.5 20h7M12 16.5V20" />,
  appliances: (
    <>
      <path d="M6 3.5h12a1 1 0 0 1 1 1v15a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1v-15a1 1 0 0 1 1-1ZM5 8h14M8 5.8h2" />
      <circle cx="12" cy="14" r="3.5" />
    </>
  ),
  furniture: <path d="M7 11V4.5a1 1 0 0 1 1-1h8a1 1 0 0 1 1 1V11M5.5 11h13v4h-13zM7.5 15v5.5M16.5 15v5.5" />,
  'home-garden': <path d="M12 20.5V11M12 13c-4 0-6.5-2-6.5-6.5C10 6.5 12 9 12 13ZM12 11c0-4 2-6.5 6.5-6.5C18.5 9 16 11 12 11ZM7 20.5h10" />,
  'tools-building': <path d="M4 8.5V5h11l4 3.5H4ZM9 8.5h3.5v11a1 1 0 0 1-1 1H10a1 1 0 0 1-1-1v-11Z" />,
  kids: (
    <>
      <path d="M4 11.5a8 8 0 0 1 8-8v8h7.5M4 11.5h15.5a6 6 0 0 1-6 5H10a6 6 0 0 1-6-5ZM19.5 11.5 21 8" />
      <circle cx="8" cy="19.5" r="1.3" />
      <circle cx="15.5" cy="19.5" r="1.3" />
    </>
  ),
  sport: (
    <>
      <circle cx="6" cy="16" r="3.5" />
      <circle cx="18" cy="16" r="3.5" />
      <path d="M6 16 9.5 9h6L18 16M9.5 9l3 7H6M12.5 16l3-7M8 7h2.5M15.5 9l-1-3h2.5" />
    </>
  ),
  fashion: <path d="M9 4c.5 1.5 1.5 2.2 3 2.2S14.5 5.5 15 4l5.5 3-2 4.5L17 11v9H7v-9l-1.5.5-2-4.5L9 4Z" />,
  hobby: (
    <>
      <path d="M9 17.5V6l10-2v11.5" />
      <circle cx="6.5" cy="17.5" r="2.5" />
      <circle cx="16.5" cy="15.5" r="2.5" />
    </>
  ),
  business: <path d="M4.5 10.5v9h15v-9M3.5 9 5.5 4.5h13l2 4.5a2.1 2.1 0 0 1-4.2 0 2.1 2.1 0 0 1-4.3 0 2.1 2.1 0 0 1-4.3 0A2.1 2.1 0 0 1 3.5 9ZM9.5 19.5v-5h5v5" />,
  pets: (
    <>
      <path d="M12 12c-2.5 0-5 2.5-5 5 0 1.5 1 2.5 2.5 2.5 1 0 1.5-.5 2.5-.5s1.5.5 2.5.5c1.5 0 2.5-1 2.5-2.5 0-2.5-2.5-5-5-5Z" />
      <path d="M5 11.5v.01M9 7v.01M15 7v.01M19 11.5v.01" strokeWidth="3.2" />
    </>
  ),
  other: <path d="M4 8l8-4 8 4v8.5l-8 4-8-4V8ZM4 8l8 4 8-4M12 12v8.5" />,
  external: <path d="M14 4h6v6M20 4l-9 9M18 14v4.5a1.5 1.5 0 0 1-1.5 1.5h-11A1.5 1.5 0 0 1 4 18.5v-11A1.5 1.5 0 0 1 5.5 6H10" />,
  warning: <path d="M12 9.5v4M12 17h.01M10.6 4.3 2.9 17.6A1.6 1.6 0 0 0 4.3 20h15.4a1.6 1.6 0 0 0 1.4-2.4L13.4 4.3a1.6 1.6 0 0 0-2.8 0Z" />,
  check: <path d="m5 12.5 4.5 4.5L19 7.5" />,
  close: <path d="M6 6l12 12M18 6 6 18" />,
  plus: <path d="M12 5v14M5 12h14" />,
  receipt: <path d="M6.5 3.5h11v17l-2-1.5-1.75 1.5L12 19l-1.75 1.5L8.5 19l-2 1.5zM9.5 8h5M9.5 11.5h5M9.5 15h3" />,
  copy: <path d="M10 9h8.5a1.5 1.5 0 0 1 1.5 1.5V19a1.5 1.5 0 0 1-1.5 1.5H10A1.5 1.5 0 0 1 8.5 19v-8.5A1.5 1.5 0 0 1 10 9M15.5 9V5.5A1.5 1.5 0 0 0 14 4H5.5A1.5 1.5 0 0 0 4 5.5V14a1.5 1.5 0 0 0 1.5 1.5h3" />,
  clock: (
    <>
      <circle cx="12" cy="12" r="8.5" />
      <path d="M12 7v5l3.5 2" />
    </>
  ),
  minus: <path d="M6 12h12" />,
  back: <path d="m14.5 5-7 7 7 7" />,
} satisfies Record<string, ReactNode>

export type IconName = keyof typeof paths

export const isIcon = (name: string): name is IconName => name in paths

export function Icon({ name, className = 'size-5' }: { name: IconName; className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      className={`shrink-0 ${className}`}
    >
      {paths[name]}
    </svg>
  )
}
