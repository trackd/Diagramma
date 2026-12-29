// Inside x64.se the page takes the site's colours and follows its light and dark switch; alone it follows the system.
const tokens = ['bg', 'panel', 'panel2', 'ink', 'muted', 'line', 'accent', 'button-ink', 'code-bg', 'code-ink', 'notice-ink'];
const page = document.documentElement;
const system = matchMedia('(prefers-color-scheme: dark)');
const listeners = new Set();

export const isDark = () => (page.dataset.siteTheme ?? (system.matches ? 'dark' : 'light')) === 'dark';
export const onTheme = listener => listeners.add(listener);
const tell = () => listeners.forEach(listener => listener(isDark()));

let site = null;
try {
    if (window.parent !== window) site = window.parent.document.documentElement;
} catch {
    // Another origin holds the page: its colours can't be read.
}

function follow() {
    const theme = site.dataset.theme;
    if (theme !== 'light' && theme !== 'dark') return;
    const styles = window.parent.getComputedStyle(site);
    for (const token of tokens) {
        const value = styles.getPropertyValue(`--${token}`);
        if (value) page.style.setProperty(`--site-${token}`, value);
    }
    page.dataset.siteTheme = theme;
}

if (site) {
    follow();
    new MutationObserver(follow).observe(site, { attributes: true, attributeFilter: ['data-theme'] });
}
new MutationObserver(tell).observe(page, { attributes: true, attributeFilter: ['data-site-theme'] });
system.addEventListener('change', tell);
