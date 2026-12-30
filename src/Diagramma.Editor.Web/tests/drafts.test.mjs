// The page's storage without a browser: drafts, their versions, and what happens when there is no room.
import assert from 'node:assert/strict';
import { beforeEach, it, mock } from 'node:test';
import * as drafts from '../wwwroot/drafts.mjs';
import * as versions from '../wwwroot/versions.mjs';

let store, room, now;
globalThis.localStorage = {
    getItem: key => store.get(key) ?? null,
    setItem(key, value) {
        const used = [...store].reduce((sum, [name, text]) => name === key ? sum : sum + name.length + text.length, 0);
        if (used + key.length + value.length > room) throw new DOMException('no room', 'QuotaExceededError');
        store.set(key, value);
    },
    removeItem: key => store.delete(key),
    key: i => [...store.keys()][i] ?? null,
    get length() { return store.size; },
};
mock.method(Date, 'now', () => now);
beforeEach(() => { store = new Map(); room = 5_000_000; now = 1_800_000_000_000; });

const texts = draft => versions.list(draft.id).map(version => version.text);
const minutes = count => { now += count * 60_000; };

it('keeps the text before a change, at most one a minute, and none without a change', () => {
    const draft = drafts.create('Plan', 'one');
    minutes(5);
    drafts.save(draft, 'one');
    assert.deepEqual(texts(draft), []);
    drafts.save(draft, 'two');
    now += 20_000;
    drafts.save(draft, 'three');
    assert.deepEqual(texts(draft), ['one']);
    now += 41_000;
    drafts.save(draft, 'four');
    assert.deepEqual(texts(draft), ['three', 'one']);
    minutes(2);
    drafts.save(draft, 'one');
    minutes(2);
    drafts.save(draft, 'five');
    assert.deepEqual(texts(draft), ['four', 'three', 'one'], 'the same text is not kept twice');
    assert.equal(drafts.source(draft.id), 'five');
});

it('the oldest go first, and those with a name stay', () => {
    const draft = drafts.create('Plan', 'start');
    assert.equal(versions.keepNamed(draft.id, 'mine', 'Before the review'), '');
    for (let i = 0; i < 60; i++) { minutes(2); drafts.save(draft, `text ${i}`); }
    const all = versions.list(draft.id);
    assert.equal(all.length, versions.most.automatic + 1);
    assert.equal(all[0].text, 'text 58');
    assert.deepEqual(all.filter(version => version.name).map(version => version.name), ['Before the review']);
    for (let i = 1; i < versions.most.named; i++) assert.equal(versions.keepNamed(draft.id, `n${i}`, `n${i}`), '');
    assert.match(versions.keepNamed(draft.id, 'x', 'x'), /Delete one first/);
});

it('all versions together have a bounded place', () => {
    const size = () => [...store].reduce((sum, [key, text]) => key.startsWith('diagramma.versions.') ? sum + text.length : sum, 0);
    let last;
    for (let d = 0; d < 6; d++) {
        last = drafts.create(`Plan ${d}`, 'x');
        for (let i = 0; i < 15; i++) { minutes(2); drafts.save(last, `${i}`.padEnd(49_000, 'y')); }
        assert.ok(JSON.stringify(versions.list(last.id)).length < versions.most.ofOne * 1.1);
    }
    assert.ok(size() < versions.most.ofAll * 1.1, String(size()));
    assert.ok(versions.list(last.id).length >= 8);
});

it('versions give up their place for the present text, which is never lost', () => {
    room = 200_000;
    const draft = drafts.create('Plan', 'start');
    for (let i = 0; i < 8; i++) { minutes(2); drafts.save(draft, `${i}`.padEnd(40_000, 'a')); }
    assert.equal(drafts.trouble(), '');
    const large = 'b'.repeat(150_000);
    minutes(2);
    drafts.save(draft, large);
    assert.equal(drafts.source(draft.id), large);
    assert.equal(drafts.trouble(), '');
    const larger = 'c'.repeat(300_000);
    minutes(2);
    drafts.save(draft, larger);
    assert.equal(drafts.trouble(), 'full');
    assert.equal(drafts.source(draft.id), larger, 'the page still has it, and not the older one');
    assert.match(versions.keepNamed(draft.id, larger, 'x'), /no room/);
    drafts.save(draft, 'short');
    assert.equal(drafts.trouble(), '');
    assert.equal(store.get(`diagramma.draft.${draft.id}`), 'short');
});

it('links cannot fill the storage, nor push out what is the reader’s', () => {
    const mine = drafts.create('Mine', 'mine');
    minutes(2);
    drafts.save(mine, 'mine, changed');
    const changed = drafts.create('From a link', 'link', true);
    drafts.save(changed, 'link, changed');
    for (let i = 0; i < 60; i++) { minutes(1); drafts.create('From a link', `link ${i}`, true); }
    let all = drafts.list();
    assert.equal(all.filter(d => d.linked).length, drafts.mostLinked.count);
    assert.equal(drafts.source(all[0].id), 'link 59');
    for (let i = 0; i < 10; i++) { minutes(1); drafts.create('Large', `${i}`.padEnd(300_000, 'z'), true); }
    all = drafts.list();
    assert.equal(all.filter(d => d.linked).length, 1);
    room = 400_000;
    drafts.create('Too large', 'q'.repeat(2_000_000), true);
    assert.equal(drafts.trouble(), 'full');
    assert.deepEqual(texts(mine), ['mine'], 'a link takes no versions away');
    assert.equal(drafts.source(mine.id), 'mine, changed');
    assert.equal(drafts.source(changed.id), 'link, changed');
    assert.ok([...store.keys()].filter(key => key.startsWith('diagramma.draft.')).length <= 3, 'nothing stays behind');
    drafts.remove(drafts.current().id);
    assert.equal(drafts.trouble(), '');
});

it('a draft that another tab deleted comes back with its next change', () => {
    const draft = drafts.create('Plan', 'one');
    drafts.remove(draft.id);
    drafts.save(draft, 'two');
    assert.deepEqual([drafts.list().map(d => d.name), drafts.source(draft.id)], [['Plan'], 'two']);
});

it('what somebody else wrote into the storage does no harm', () => {
    const draft = drafts.create('Plan', 'one');
    for (const text of ['', 'x', '{}', '[null, 1, {"id": 1}, {"id": "a", "text": "t", "time": "now"}]']) {
        store.set(`diagramma.versions.${draft.id}`, text);
        assert.deepEqual(versions.list(draft.id), []);
    }
    store.set('diagramma.drafts', '[null, 3, {"id": "a"}]');
    assert.deepEqual(drafts.list(), []);
    minutes(2);
    drafts.save(draft, 'two');
    assert.equal(drafts.source(draft.id), 'two');
});
