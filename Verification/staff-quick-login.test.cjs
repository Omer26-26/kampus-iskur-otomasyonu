const { readFileSync } = require('node:fs');
const vm = require('node:vm');
const assert = require('node:assert/strict');

const source = readFileSync('wwwroot/js/login-modal.js', 'utf8');

function setup(saved = null, seed = { username: '', label: '' }) {
    const storage = new Map();
    if (saved !== null) storage.set('iskur.staffQuickLogin.v1', saved);
    const localStorage = {
        getItem(key) { return storage.get(key) ?? null; },
        setItem(key, value) { storage.set(key, value); },
        removeItem(key) { storage.delete(key); }
    };
    function node() {
        return {
            children: [], handlers: {}, classList: { add() {}, remove() {} },
            append(...children) { this.children.push(...children); },
            replaceChildren() { this.children = []; },
            setAttribute() {},
            addEventListener(name, handler) { this.handlers[name] = handler; },
            focus() { this.focused = true; },
            querySelector() { return null; }
        };
    }
    const list = node();
    const clear = node();
    const container = node();
    container.dataset = { newStaffUsername: seed.username, newStaffLabel: seed.label };
    container.querySelector = selector => ({
        '[data-staff-quick-list]': list,
        '[data-staff-quick-clear]': clear
    })[selector] ?? null;
    const username = node();
    const password = node();
    password.value = 'must-not-survive';
    const ids = {
        staffQuickLogin: container,
        adminLoginUsername: username,
        adminLoginPass: password,
        roleBtnStudent: node(), roleBtnAdmin: node(),
        paneStudentLogin: node(), paneAdminLogin: node()
    };
    const ready = [];
    const document = {
        getElementById(id) { return ids[id] ?? null; },
        querySelectorAll() { return []; },
        createElement() { return node(); },
        addEventListener(name, handler) {
            if (name === 'DOMContentLoaded') ready.push(handler);
        }
    };
    vm.runInNewContext(source, { document, window: { localStorage } });
    ready.forEach(handler => handler());
    return { storage, container, list, clear, username, password };
}

const created = setup(null, {
    username: 'birim.sorumlusu@selcuk.edu.tr', label: 'Yeni Sorumlu'
});
assert.equal(created.container.hidden, false);
assert.equal(created.list.children.length, 1);
assert.deepEqual(JSON.parse(created.storage.get('iskur.staffQuickLogin.v1')),
    [{ username: 'birim.sorumlusu@selcuk.edu.tr', label: 'Yeni Sorumlu' }]);
assert.equal(created.storage.get('iskur.staffQuickLogin.v1').includes('must-not-survive'), false);
created.list.children[0].handlers.click();
assert.equal(created.username.value, 'birim.sorumlusu@selcuk.edu.tr');
assert.equal(created.password.value, '');
assert.equal(created.password.focused, true);

const reopened = setup(created.storage.get('iskur.staffQuickLogin.v1'));
assert.equal(reopened.list.children.length, 1);
reopened.clear.handlers.click();
assert.equal(reopened.container.hidden, true);
assert.equal(reopened.storage.has('iskur.staffQuickLogin.v1'), false);

const malformed = setup('[{"username":"attacker@example.com","label":"Other"}]');
assert.equal(malformed.container.hidden, true);
console.log('Staff quick login: browser-local username shortcut requires a password.');
