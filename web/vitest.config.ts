import { defineConfig, mergeConfig } from 'vitest/config'
import vite from './vite.config.ts'

// Kiểm thử logic chạy trong Node; tệp kiểm thử giao diện ghi `// @vitest-environment jsdom` ở dòng đầu.
export default mergeConfig(vite, defineConfig({ test: { setupFiles: ['src/test-setup.ts'], restoreMocks: true } }))
