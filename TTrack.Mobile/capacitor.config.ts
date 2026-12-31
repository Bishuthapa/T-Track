import type { CapacitorConfig } from '@capacitor/cli'

const config: CapacitorConfig = {
  appId: 'com.ttrack.mobile',
  appName: 'T-Track',
  webDir: 'dist',
  // Requests go through Android's own HTTP stack, so the API needs no CORS rules for the app.
  plugins: { CapacitorHttp: { enabled: true } },
}

export default config
