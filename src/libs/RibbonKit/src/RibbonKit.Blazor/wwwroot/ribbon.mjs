const instances = new WeakMap();
const catalogType = 'application/x-ribbonkit-catalog-v1';
const localType = 'application/x-ribbonkit-local-v1';

export function setExternalDrag(event, scope, item) {
    if (!event.dataTransfer || !scope || typeof item?.actionKey !== 'string') return false;
    event.dataTransfer.setData(catalogType, JSON.stringify({ scope, item }));
    event.dataTransfer.effectAllowed = 'copy';
    return true;
}

export function nextTabIndex(index, key, count, vertical) {
    if (count <= 0 || index < 0) return -1;
    if (key === 'Home') return 0;
    if (key === 'End') return count - 1;
    if (key === (vertical ? 'ArrowDown' : 'ArrowRight')) return (index + 1) % count;
    if (key === (vertical ? 'ArrowUp' : 'ArrowLeft')) return (index + count - 1) % count;
    return -1;
}

const findNode = (root, id) => [...root.querySelectorAll('[data-rk-node]')]
    .find(element => element.dataset.rkNode === id && element.closest('[data-rk-root]') === root);

export function focusNode(root, id) {
    const element = findNode(root, id);
    const target = element?.matches('button, a, input') ? element : element?.querySelector('button:not(:disabled), a, input:not(:disabled)');
    (target ?? root.querySelector('[role=tab][aria-selected=true]'))?.focus();
}

export function openMenu(root, menu, id) {
    const anchor = findNode(root, id);
    if (!anchor || !menu?.isConnected) return;
    if (!menu.open) menu.show();
    const rect = anchor.getBoundingClientRect();
    const win = root.ownerDocument.defaultView;
    const bounds = menu.getBoundingClientRect();
    menu.style.left = `${Math.max(6, Math.min(rect.left, win.innerWidth - bounds.width - 6))}px`;
    menu.style.top = `${Math.max(6, Math.min(rect.bottom + 3, win.innerHeight - bounds.height - 6))}px`;
    menu.querySelector('input, button:not(:disabled)')?.focus();
}

function insertionAt(node, x, y, vertical) {
    const rect = node.getBoundingClientRect();
    const sibling = node.nextElementSibling ?? node.previousElementSibling;
    const siblingRect = sibling?.getBoundingClientRect();
    const stacked = vertical || (node.dataset.rkKind === 'item' && siblingRect?.left === rect.left);
    const after = stacked ? y >= (rect.top + rect.bottom) / 2 : x >= (rect.left + rect.right) / 2;
    return {
        element: node,
        parent: node.dataset.rkParent,
        before: (after ? node.nextElementSibling : node)?.dataset.rkNode ?? null,
        marker: `${after ? 'after' : 'before'}-${stacked ? 'block' : 'inline'}`
    };
}

function readExternal(transfer, scope) {
    if (!scope) return null;
    try {
        const payload = JSON.parse(transfer.getData(catalogType));
        const item = payload?.item;
        if (payload?.scope !== scope || typeof item?.actionKey !== 'string' || !item.actionKey.length || item.actionKey.length > 512)
            return null;
        return {
            actionKey: item.actionKey,
            title: typeof item.title === 'string' ? item.title.slice(0, 120) : null,
            iconKey: typeof item.iconKey === 'string' ? item.iconKey.slice(0, 120) : null,
            size: [1, 2, 3].includes(item.size) ? item.size : 2
        };
    } catch {
        return null;
    }
}

export function attach(root, receiver) {
    dispose(root);
    const document = root.ownerDocument;
    const belongs = element => element?.closest?.('[data-rk-root]') === root;
    const vertical = () => root.matches('.rk-left, .rk-right');
    const editing = () => root.dataset.rkEditing === 'true';
    let drag;
    let marker;
    let hover;
    let hoverTimer;

    const invoke = (method, ...args) => receiver.invokeMethodAsync(method, ...args)
        .catch(error => console.error('Не удалось применить действие ленты.', error));

    const clearMarker = () => { marker?.removeAttribute('data-rk-marker'); marker = undefined; };
    const clearHover = () => { clearTimeout(hoverTimer); hover = undefined; };
    const reset = () => { drag = undefined; clearMarker(); clearHover(); };

    const dragstart = event => {
        reset();
        if (!editing() || !event.dataTransfer) return;
        const source = event.target.closest('[draggable=true]');
        if (!source) return;
        if (belongs(source)) {
            const node = source.closest('[data-rk-node]');
            if (!node) return;
            drag = { id: node.dataset.rkNode, kind: node.dataset.rkKind };
            event.dataTransfer.setData(localType, root.dataset.rkRoot);
            event.dataTransfer.effectAllowed = 'move';
        } else if (root.dataset.rkExternalScope && source.dataset.ribbonCatalogScope === root.dataset.rkExternalScope) {
            setExternalDrag(event, root.dataset.rkExternalScope, { actionKey: source.dataset.ribbonCatalog });
        }
    };

    const targetAt = (event, kind) => {
        if (!belongs(event.target)) return null;
        const tab = event.target.closest('[data-rk-tab]');
        const group = event.target.closest('[data-rk-kind=group]');
        const node = event.target.closest('[data-rk-kind=item]');
        if (tab) {
            if (kind === 'tab') return insertionAt(tab, event.clientX, event.clientY, vertical());
            const parent = kind === 'group' ? (tab.dataset.rkTabAdd === 'true' ? tab.dataset.rkTab : null) : tab.dataset.rkTabGroup;
            return parent ? { element: tab, parent, before: null, marker: 'end' } : null;
        }
        if (kind === 'group') return group ? insertionAt(group, event.clientX, event.clientY, vertical()) : null;
        if (kind !== 'item') return null;
        const target = event.target.closest('[data-rk-target]');
        if (!target) return null;
        return node && node.dataset.rkParent === target.dataset.rkTarget
            ? insertionAt(node, event.clientX, event.clientY, vertical())
            : { element: target, parent: target.dataset.rkTarget, before: null, marker: 'end' };
    };

    const isExternal = event => root.dataset.rkExternalScope && event.dataTransfer?.types.includes(catalogType);

    const dragover = event => {
        if (!editing() || !event.dataTransfer) return;
        const external = isExternal(event);
        if (!drag && !external) return;
        const target = targetAt(event, drag?.kind ?? 'item');
        clearMarker();
        if (!target || (drag && (target.before === drag.id || target.element.dataset.rkNode === drag.id))) {
            clearHover();
            return;
        }
        event.preventDefault();
        event.stopPropagation();
        event.dataTransfer.dropEffect = drag ? 'move' : 'copy';
        marker = target.element;
        marker.dataset.rkMarker = target.marker;
        const tab = target.element.dataset.rkTab;
        if (external && tab && target.element.getAttribute('aria-selected') !== 'true') {
            if (hover !== tab) {
                clearHover();
                hover = tab;
                hoverTimer = setTimeout(() => void invoke('RibbonHoverTab', tab), 350);
            }
        } else {
            clearHover();
        }
        const scroller = event.target.closest('.rk-panel, .rk-tabs');
        if (scroller) {
            const rect = scroller.getBoundingClientRect();
            const coordinate = vertical() ? event.clientY : event.clientX;
            const [start, end] = vertical() ? [rect.top, rect.bottom] : [rect.left, rect.right];
            const scroll = coordinate < start + 22 ? -10 : coordinate > end - 22 ? 10 : 0;
            if (scroll) scroller.scrollBy(vertical() ? 0 : scroll, vertical() ? scroll : 0);
        }
    };

    const drop = event => {
        if (!editing() || !event.dataTransfer || (!drag && !isExternal(event))) return;
        const target = targetAt(event, drag?.kind ?? 'item');
        if (!target || !target.parent) { reset(); return; }
        event.preventDefault();
        event.stopPropagation();
        if (drag && event.dataTransfer.getData(localType) === root.dataset.rkRoot && target.before !== drag.id && target.element.dataset.rkNode !== drag.id) {
            void invoke('RibbonMove', drag.id, target.parent, target.before);
        } else if (!drag) {
            const item = readExternal(event.dataTransfer, root.dataset.rkExternalScope);
            if (item) void invoke('RibbonDrop', item, target.parent, target.before);
        }
        reset();
    };

    const dragleave = event => {
        if (!belongs(event.relatedTarget)) { clearMarker(); clearHover(); }
    };

    const keydown = event => {
        if (!belongs(event.target) || event.altKey || event.ctrlKey || event.metaKey) return;
        const menu = event.target.closest('.rk-menu[open]');
        if (menu && event.key === 'Escape') {
            event.preventDefault();
            menu.close();
            return;
        }
        const node = event.target.closest('[data-rk-node]');
        if (editing() && node && (event.key === 'ContextMenu' || event.key === 'F10' && event.shiftKey)) {
            event.preventDefault();
            void invoke('RibbonMenu', node.dataset.rkNode);
            return;
        }
        const tab = event.target.closest('[role=tab]');
        if (!tab) return;
        const tabs = [...tab.closest('[role=tablist]').querySelectorAll('[role=tab]')];
        const index = nextTabIndex(tabs.indexOf(tab), event.key, tabs.length, vertical());
        if (index < 0) return;
        event.preventDefault();
        tabs[index].focus();
        tabs[index].click();
    };

    const pointerdown = event => {
        const menu = root.querySelector('.rk-menu[open]');
        if (menu && !menu.contains(event.target)) menu.close();
        const error = root.querySelector('.rk-error[open]');
        if (error && !error.contains(event.target)) error.open = false;
    };

    document.addEventListener('dragstart', dragstart, true);
    document.addEventListener('dragend', reset, true);
    document.addEventListener('pointerdown', pointerdown, true);
    root.addEventListener('dragover', dragover);
    root.addEventListener('dragleave', dragleave);
    root.addEventListener('drop', drop);
    root.addEventListener('keydown', keydown);
    instances.set(root, () => {
        document.removeEventListener('dragstart', dragstart, true);
        document.removeEventListener('dragend', reset, true);
        document.removeEventListener('pointerdown', pointerdown, true);
        root.removeEventListener('dragover', dragover);
        root.removeEventListener('dragleave', dragleave);
        root.removeEventListener('drop', drop);
        root.removeEventListener('keydown', keydown);
        reset();
    });
}

export function dispose(root) {
    instances.get(root)?.();
    instances.delete(root);
}
