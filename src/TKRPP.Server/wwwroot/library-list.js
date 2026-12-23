const alphabet = new Intl.Collator('ru', { sensitivity: 'base', numeric: true });

function title(item) {
    return item.name ?? item.topic;
}

export function selectItems(items, query, sort) {
    const term = query.trim().toLowerCase();
    const matches = term
        ? items.filter(item => title(item).toLowerCase().includes(term)
            || item.keywords?.some(keyword => keyword.toLowerCase().includes(term)))
        : items.slice();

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
