'use strict';

// Address if it has a scheme, or is one word with a dot / localhost (e.g. "github.com", "localhost:3000").
function toUrl(text) {
    if (/^[a-z][a-z0-9+.-]*:\/\//i.test(text) || /^about:/i.test(text)) return text;
    if (!/\s/.test(text) && /^(localhost|[^/]+\.[a-z]{2,})(:\d+)?(\/.*)?$/i.test(text)) return 'https://' + text;
    return null;
}

document.getElementById('search').addEventListener('submit', (e) => {
    e.preventDefault();
    const text = document.getElementById('q').value.trim();
    if (!text) return;
    const url = toUrl(text);
    if (url) location.href = url;
    else browser.search.query({ text, disposition: 'CURRENT_TAB' });
});

function link(url, title, icon) {
    const a = document.createElement('a');
    a.href = url;
    a.title = url;
    if (icon) {
        const img = document.createElement('img');
        img.src = icon;
        img.alt = '';
        a.append(img);
    }
    const span = document.createElement('span');
    span.textContent = title || url;
    a.append(span);
    return a;
}

function empty(list, text) {
    const li = document.createElement('li');
    li.className = 'empty';
    li.textContent = text;
    list.append(li);
}

async function renderTopSites() {
    const list = document.getElementById('top');
    const sites = await browser.topSites.get({ newtab: true, includeFavicon: true, limit: 12 });
    for (const s of sites) {
        const li = document.createElement('li');
        li.append(link(s.url, s.title, s.favicon));
        list.append(li);
    }
    if (!sites.length) empty(list, 'no top sites yet');
}

// Bookmarks toolbar, folders shown as nested lists.
function renderNodes(nodes, list) {
    for (const n of nodes) {
        if (n.type === 'separator') continue;
        const li = document.createElement('li');
        if (n.url) {
            li.append(link(n.url, n.title));
        } else {
            const label = document.createElement('div');
            label.className = 'folder';
            label.textContent = '▾ ' + (n.title || 'folder');
            const sub = document.createElement('ul');
            renderNodes(n.children || [], sub);
            li.append(label, sub);
        }
        list.append(li);
    }
}

async function renderBookmarks() {
    const list = document.getElementById('bookmarks');
    const [toolbar] = await browser.bookmarks.getSubTree('toolbar_____');
    renderNodes(toolbar.children || [], list);
    if (!list.children.length) empty(list, 'no bookmarks on the toolbar');
}

renderTopSites();
renderBookmarks();
