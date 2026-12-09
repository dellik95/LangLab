# LangLab Mobile Wrapper (Capacitor + Angular 22 PWA)

This directory contains the Capacitor configuration for packaging the Angular 22 LangLab web application (`src/frontend/langlab-web`) into native iOS and Android binaries with full offline course support (IndexedDB + `/api/me/offline/*` idempotent sync).

## Prerequisites
- Node.js 22+
- Xcode 16+ (for iOS) / Android Studio (for Android)

## Packaging Steps
```bash
# 1. Build production Angular bundle
cd src/frontend/langlab-web
npm run build

# 2. Initialize & sync Capacitor native projects from src/mobile
cd ../../mobile
npm init -y
npm install @capacitor/core @capacitor/cli @capacitor/ios @capacitor/android
npx cap add ios
npx cap add android
npx cap sync
```

## Security & Privacy Guarantees
- Private offline manifests and queued learning actions are stored per-user in IndexedDB (`langlab_offline_v1`).
- Signing out (`SessionCoordinator.logout()`) automatically wipes all cached offline course packages and queued sync actions from the device.
- Offline sync events are idempotent per `(UserId, ClientEventId)` and verify entitlement & lesson revision on the server.
