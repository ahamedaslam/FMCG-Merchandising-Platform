import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { modals } from '@mantine/modals';
import { notifications } from '@mantine/notifications';
import { afterEach, vi } from 'vitest';

// findBy*/waitFor wait 1 s by default, which is too short when all test files run in parallel on a
// slower PC (pages render correctly, just later). 5 s keeps genuine failures quick to report.
configure({ asyncUtilTimeout: 5_000 });

// jsdom lacks a few browser APIs that Mantine uses (media queries, element resizing, scrolling).
Object.defineProperty(window, 'matchMedia', {
  writable: true,
  value: vi.fn().mockImplementation((query: string) => ({
    matches: false,
    media: query,
    onchange: null,
    addListener: vi.fn(),
    removeListener: vi.fn(),
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    dispatchEvent: vi.fn(),
  })),
});

class ResizeObserverStub {
  observe() {}
  unobserve() {}
  disconnect() {}
}
window.ResizeObserver = ResizeObserverStub as unknown as typeof ResizeObserver;
window.HTMLElement.prototype.scrollIntoView = vi.fn();

// Auto-growing textareas listen for web-font loading, which jsdom doesn't implement.
Object.defineProperty(document, 'fonts', {
  value: { addEventListener: vi.fn(), removeEventListener: vi.fn(), ready: Promise.resolve() },
  configurable: true,
});

// Local previews of picked files (product image).
URL.createObjectURL = vi.fn((blob: Blob) => `blob:test/${blob instanceof File ? blob.name : 'file'}`);
URL.revokeObjectURL = vi.fn();

const { getComputedStyle } = window;
window.getComputedStyle = (element: Element) => getComputedStyle(element);

// Mantine keeps notifications and modals in module-level stores: clear them so one test's
// toasts can't appear in the next.
afterEach(() => {
  cleanup();
  notifications.clean();
  modals.closeAll();
});
