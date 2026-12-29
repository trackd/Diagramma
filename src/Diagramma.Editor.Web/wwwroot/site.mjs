// Inside x64.se the page takes the site's colours and follows its light and dark switch; alone it follows the system.
const tokens = ['bg', 'panel', 'panel2', 'ink', 'muted', 'line', 'accent', 'button-ink', 'code-bg', 'code-ink'];

/** `use(theme)` gets `light` or `dark` at once and at each change; never when no site is around the page. */
export function followSite(use) {
    let site = null;
    try {
        if (window.parent !== window) site = window.parent.document.documentElement;
    } catch {
        // Another origin holds the page: its colours can't be read.
    }
    if (!site) return;
    const follow = () => {
        const { theme } = site.dataset;
        if (theme !== 'light' && theme !== 'dark') return;
        const styles = window.parent.getComputedStyle(site);
        for (const token of tokens) {
            const value = styles.getPropertyValue(`--${token}`);
            if (value) document.documentElement.style.setProperty(`--diagramma-${token === 'button-ink' ? 'accent-ink' : token}`, value);
        }
        use(theme);
    };
    follow();
    new MutationObserver(follow).observe(site, { attributes: true, attributeFilter: ['data-theme'] });
}
