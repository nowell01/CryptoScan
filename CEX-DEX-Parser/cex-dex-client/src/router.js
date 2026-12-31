import { useSyncExternalStore } from 'react';

export const HOME = '/';
export const DASHBOARD = '/dashboard';

const listeners = new Set();
const subscribe = listener => {
  listeners.add(listener);
  window.addEventListener('popstate', listener); // back and forward buttons
  return () => {
    listeners.delete(listener);
    window.removeEventListener('popstate', listener);
  };
};
const getPath = () => window.location.pathname.replace(/\/+$/, '') || HOME;

/** Path of the current page, kept in step with the address bar. */
export const usePath = () => useSyncExternalStore(subscribe, getPath);

/** Props for an `<a>` that changes page without a full load. Ctrl-click and new-tab clicks still work. */
export const linkTo = path => ({
  href: path,
  onClick: e => {
    if (e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
    e.preventDefault();
    window.history.pushState(null, '', path);
    listeners.forEach(listener => listener());
  },
});
