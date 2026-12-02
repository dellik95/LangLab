# LangLab Manual Accessibility Release Checklist (WCAG 2.1 AA)

Run this checklist alongside automated `@axe-core/playwright` checks before every release to `main`:

1. **Keyboard-Only Navigation**
   - Tab through PublicShell, StudentShell, and AdminShell headers/sidebars with visible focus rings.
   - Verify "Skip to main content" link appears on first `Tab` and moves focus to `#main-content`.
   - Confirm mobile menu and `<ll-confirm-dialog>` trap focus and close on `Escape`.
2. **Forms & Error Announcements**
   - Submit Register, Login, Onboarding, and Admin Course forms with missing/invalid data.
   - Confirm inline field errors are linked via `aria-describedby` and form-level alerts use `role="alert"`.
3. **Target Language Screen-Reader Markup (WCAG 3.1.2)**
   - Verify Spanish lesson examples and landing sample phrases carry `lang="es"` and `dir="ltr"`.
   - Verify `<ll-char-palette-input>` buttons insert special characters (`ñ, á, é, í, ó, ú, ü, ¿, ¡`) at caret position and can be activated via keyboard.
4. **Color Contrast & Themes**
   - Verify text/icon contrast >= 4.5:1 (normal text) and >= 3:1 (large text & UI controls) in both Light and Dark themes.
   - Confirm `prefers-reduced-motion: reduce` disables non-essential transitions.
5. **Localization (UK / EN)**
   - Switch between `UK` and `EN` via `<ll-locale-switcher>` and verify `<html lang="...">` updates immediately with zero untranslated keys.
