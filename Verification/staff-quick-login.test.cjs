const { readFileSync } = require('node:fs');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const test = require('node:test');

const source = readFileSync('wwwroot/js/login-modal.js', 'utf8');

function setup(saved = null, seed = { username: '', label: '' }, readCredential) {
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
    const studentUsername = node();
    const studentPassword = node();
    const studentButton = node();
    studentButton.dataset = { quickStudentNo: '990101905' };
    const ids = {
        staffQuickLogin: container,
        adminLoginUsername: username,
        adminLoginPass: password,
        studentLoginEmail: studentUsername,
        studentLoginPass: studentPassword,
        roleBtnStudent: node(), roleBtnAdmin: node(),
        paneStudentLogin: node(), paneAdminLogin: node()
    };
    const ready = [];
    const document = {
        getElementById(id) { return ids[id] ?? null; },
        querySelectorAll(selector) { return selector === '[data-quick-student-no]' ? [studentButton] : []; },
        createElement() { return node(); },
        addEventListener(name, handler) {
            if (name === 'DOMContentLoaded') ready.push(handler);
        }
    };
    const window = { localStorage };
    if (readCredential) Object.assign(window, {
        isSecureContext: true, PasswordCredential: function() {}, navigator: { credentials: { get: readCredential } }
    });
    vm.runInNewContext(source, { document, window, AbortController });
    ready.forEach(handler => handler());
    return { storage, container, list, clear, username, password, studentUsername, studentPassword, studentButton };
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
test('matching saved password fills the masked input without writing to storage', async () => {
    const account = { username: 'birim.sorumlusu@selcuk.edu.tr', label: 'Sorumlu' };
    const context = setup(null, account, async options => {
        assert.equal(options.password, true);
        return { type: 'password', id: 'birim.sorumlusu', password: 'fixture-secret' };
    });
    context.password.type = 'text';
    await context.list.children[0].handlers.click();
    assert.equal(context.password.type, 'password');
    assert.equal(context.password.value, 'fixture-secret');
    assert.deepEqual(JSON.parse(context.storage.get('iskur.staffQuickLogin.v1')), [account]);
});

test('a credential for a different account is ignored', async () => {
    const context = setup(null, { username: '233301066', label: 'Yönetici' }, async () =>
        ({ type: 'password', id: '233301066@selcuk.edu.tr', password: 'unrelated' }));
    await context.list.children[0].handlers.click();
    assert.equal(context.password.value, '');
});

test('a stale password prompt cannot fill another shortcut or overwrite typing', async () => {
    const pending = [];
    const saved = JSON.stringify([{ username: 'birinci@selcuk.edu.tr', label: 'Bir' },
        { username: 'ikinci@selcuk.edu.tr', label: 'İki' }]);
    const context = setup(saved, { username: '', label: '' }, options => new Promise(resolve => pending.push({ options, resolve })));
    const first = context.list.children[0].handlers.click();
    const second = context.list.children[1].handlers.click();
    assert.equal(pending[0].options.signal.aborted, true);
    pending[0].resolve({ type: 'password', id: 'birinci', password: 'stale' });
    await first;
    assert.equal(context.username.value, 'ikinci@selcuk.edu.tr');
    assert.equal(context.password.value, '');
    context.password.value = 'typed-manually';
    pending[1].resolve({ type: 'password', id: 'ikinci', password: 'saved' });
    await second;
    assert.equal(context.password.value, 'typed-manually');
});

test('the student shortcut fills a saved password for its student number', async () => {
    const context = setup(null, undefined, async () =>
        ({ type: 'password', id: '990101905', password: '012345' }));
    await context.studentButton.handlers.click();
    assert.equal(context.studentUsername.value, '990101905');
    assert.equal(context.studentPassword.value, '012345');
});
