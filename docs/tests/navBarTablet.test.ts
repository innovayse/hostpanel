import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

/** The theme stylesheet, read as text. */
const css = readFileSync(join(__dirname, '..', '.vitepress', 'theme', 'custom.css'), 'utf8')

/** Body of the tablet media block that folds the top bar menu into the hamburger. */
const tabletBlock = (): string => {
  const start = css.indexOf('@media (min-width: 768px) and (max-width: 1279px)')
  expect(start).toBeGreaterThan(-1)
  return css.slice(start, css.indexOf('\n}\n', start))
}

describe('top bar on tablets', () => {
  it('hides the link menu and the "more" menu from 768px to 1279px', () => {
    expect(tabletBlock()).toMatch(/\.VPNavBar \.VPNavBarMenu,\s*\.VPNavBar \.VPNavBarExtra \{\s*display: none;/)
  })

  it('shows the hamburger and its full-screen menu instead', () => {
    const block = tabletBlock()
    expect(block).toMatch(/\.VPNavBar \.VPNavBarHamburger \{\s*display: flex;/)
    expect(block).toMatch(/\.VPNav \.VPNavScreen \{\s*display: block;/)
  })
})
