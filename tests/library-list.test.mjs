import assert from 'node:assert/strict';
import test from 'node:test';
import { selectItems } from '../src/TKRPP.Server/wwwroot/library-list.js';

const cards = [
    { id: 1, topic: 'Ядро', keywords: ['мембрана', 'клетка'] },
    { id: 2, topic: 'Анатомия', keywords: ['ткань'] },
    { id: 3, topic: 'Клеточная теория', keywords: [] },
];

const decks = [
    { name: 'Физика', cardIds: [1, 2] },
    { name: 'Биология', cardIds: [] },
    { name: 'Математика', cardIds: [3] },
];

test('поиск учитывает тему и ключевые слова, игнорирует регистр и пробелы по краям', () => {
    assert.deepEqual(selectItems(cards, '  КЛЕТ  ', 'az'), [cards[2], cards[0]]);
    assert.deepEqual(selectItems(cards, 'яд', 'oldest'), [cards[0]]);
    assert.deepEqual(selectItems(cards, 'нет совпадений', 'newest'), []);
});

test('все части запроса должны встретиться в теме или ключевых словах одной карточки', () => {
    assert.deepEqual(selectItems(cards, '  КЛЕТ   ядр\tмемб ', 'az'), [cards[0]]);
    assert.deepEqual(selectItems(cards, 'теор клет', 'az'), [cards[2]]);
    assert.deepEqual(selectItems(cards, 'ядро ткань', 'az'), []);
});

test('поиск различает одноимённые колоды по ключевым словам их карточек', () => {
    const biology = [[], [1], [2], [1, 2]].map(cardIds => ({ name: 'Биология', cardIds }));
    assert.deepEqual(selectItems(biology, 'БИО клетка', 'most', cards), [biology[3], biology[1]]);
    assert.deepEqual(selectItems(biology, 'ткань био клет', 'az', cards), [biology[3]]);
    assert.deepEqual(selectItems(biology, 'био теория', 'az', cards), []);
    assert.deepEqual(selectItems(biology, 'био', 'oldest', cards), biology);
    assert.deepEqual(selectItems(biology, 'био клетка', 'az', cards.slice(1)), []);
});

test('поиск колод и сортировка по числу карточек работают вместе', () => {
    assert.deepEqual(selectItems(decks, 'ИКА', 'fewest'), [decks[2], decks[0]]);
    assert.deepEqual(selectItems(decks, '', 'most'), [decks[0], decks[2], decks[1]]);
    assert.deepEqual(selectItems(decks, 'био', 'az'), [decks[1]]);
});

test('сортировка по алфавиту и времени сохраняет исходный порядок добавления', () => {
    const members = [cards[1], cards[0], cards[2]];
    assert.deepEqual(selectItems(members, '', 'za'), [cards[0], cards[2], cards[1]]);
    assert.deepEqual(selectItems(members, '  ', 'newest'), [cards[2], cards[0], cards[1]]);
    assert.deepEqual(selectItems(members, '', 'oldest'), [cards[1], cards[0], cards[2]]);
    assert.deepEqual(members, [cards[1], cards[0], cards[2]]);
});
