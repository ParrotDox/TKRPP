const alphabet = new Intl.Collator('ru', { sensitivity: 'base', numeric: true });

function title(item) {
    return item.name ?? item.topic;
}

function filterItems(items, query, libraryCards) {
    const terms = query.toLowerCase().match(/\S+/g);
    if (!terms) return items.slice();

    const keywordsById = new Map(libraryCards.map(card => [card.id, card.keywords]));
    return items.filter(item => {
        const keywords = item.cardIds
            ? item.cardIds.flatMap(id => keywordsById.get(id) ?? [])
            : item.keywords ?? [];
        const fields = [title(item), ...keywords].map(value => value.toLowerCase());
        return terms.every(term => fields.some(field => field.includes(term)));
    });
}

export function selectItems(items, query, sort, libraryCards = []) {
    const matches = filterItems(items, query, libraryCards);

    // The API returns creation order for the library and insertion order for deck members.
    switch (sort) {
        case 'newest':
            return matches.reverse();
        case 'az':
            return matches.sort((a, b) => alphabet.compare(title(a), title(b)));
        case 'za':
            return matches.sort((a, b) => alphabet.compare(title(b), title(a)));
        case 'most':
            return matches.sort((a, b) => b.cardIds.length - a.cardIds.length);
        case 'fewest':
            return matches.sort((a, b) => a.cardIds.length - b.cardIds.length);
        default:
            return matches;
    }
}
