(() => {
    'use strict';

    const useMock = new URLSearchParams(window.location.search).get('mock') === '1';
    const MAX_GENERATION_TEXT_LENGTH = 50000;

    class ApiError extends Error {
        constructor(status, code, message) {
            super(message);
            this.name = 'ApiError';
            this.status = status;
            this.code = code;
        }
    }

    const delay = (ms = 250) => new Promise((resolve) => setTimeout(resolve, ms));
    const clone = (value) => JSON.parse(JSON.stringify(value));
    const newId = () => (crypto && typeof crypto.randomUUID === 'function'
        ? crypto.randomUUID()
        : 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
            const r = Math.floor(Math.random() * 16);
            const v = c === 'x' ? r : (r % 4) + 8;
            return v.toString(16);
        }));

    function collectKeywords(cards) {
        const seen = new Set();
        const result = [];
        for (const card of cards) {
            for (const keyword of card.keywords || []) {
                const key = keyword.toLowerCase();
                if (!seen.has(key)) {
                    seen.add(key);
                    result.push(keyword);
                }
            }
        }
        return result;
    }

    // ---------- Заглушка в памяти (?mock=1) ----------
    const mockStore = {
        decks: [
            {
                id: '11111111-1111-4111-8111-111111111111',
                name: 'Математический анализ',
                cardIds: ['aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa'],
            },
            {
                id: '22222222-2222-4222-8222-222222222222',
                name: 'История России',
                cardIds: [],
            },
        ],
        cards: [
            {
                id: 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',
                topic: 'Производная функции',
                summary: 'Производная описывает скорость изменения функции в точке.',
                conspect: 'Производная функции в точке — предел отношения приращения функции к приращению аргумента. Геометрически она равна угловому коэффициенту касательной к графику.',
                tasks: [
                    'Найдите производную функции f(x) = x².',
                    'Объясните геометрический смысл производной.',
                ],
                keywords: ['производная', 'предел', 'касательная'],
            },
            {
                id: 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb',
                topic: 'Круговорот воды в природе',
                summary: 'Вода переходит из одного агрегатного состояния в другое под действием тепла и холода.',
                conspect: 'Под действием тепла вода испаряется с поверхности водоёмов. Пар поднимается вверх, охлаждается и конденсируется в капли, из которых образуются облака. Затем осадки возвращают воду на землю.',
                tasks: [
                    'Опишите этапы круговорота воды.',
                    'Приведите пример конденсации в быту.',
                ],
                keywords: ['испарение', 'конденсация', 'осадки'],
            },
        ],
    };

    const mock = {
        async getLibrary(filters = {}) {
            await delay(200);
            const query = typeof filters.q === 'string' ? filters.q.trim() : '';
            const keyword = typeof filters.keyword === 'string' ? filters.keyword.trim() : '';
            const deckId = typeof filters.deckId === 'string' ? filters.deckId.trim() : '';
            const tokens = query
                ? query.split(/\s+/).filter(Boolean).map((token) => token.toLowerCase())
                : [];
            let cards = mockStore.cards;

            if (deckId) {
                const deck = mockStore.decks.find((item) => item.id === deckId);
                if (!deck) {
                    throw new ApiError(404, 'ERR_NOT_FOUND', 'Колода не найдена.');
                }
                const deckCardIds = new Set(deck.cardIds);
                cards = cards.filter((card) => deckCardIds.has(card.id));
            }

            if (tokens.length) {
                cards = cards.filter((card) => {
                    const haystack = [
                        card.topic,
                        card.summary,
                        card.conspect,
                        ...(card.tasks || []),
                        ...(card.keywords || []),
                    ].join(' ').toLowerCase();
                    return tokens.every((token) => haystack.includes(token));
                });
            }

            if (keyword) {
                const normalized = keyword.toLowerCase();
                cards = cards.filter((card) => (card.keywords || [])
                    .some((item) => item.toLowerCase() === normalized));
            }

            return clone({
                decks: mockStore.decks,
                cards,
                keywords: collectKeywords(mockStore.cards),
            });
        },

        async createDeck(name) {
            await delay();
            const trimmed = typeof name === 'string' ? name.trim() : '';
            if (!trimmed || [...trimmed].length > 100) {
                throw new ApiError(400, 'ERR_VALIDATION', 'Проверьте название колоды: от 1 до 100 символов.');
            }
            const deck = { id: newId(), name: trimmed, cardIds: [] };
            mockStore.decks.push(deck);
            return clone(deck);
        },

        async deleteDeck(deckId) {
            await delay();
            const index = mockStore.decks.findIndex((deck) => deck.id === deckId);
            if (index === -1) {
                throw new ApiError(404, 'ERR_NOT_FOUND', 'Колода не найдена.');
            }
            mockStore.decks.splice(index, 1);
            return null;
        },

        async replaceDeckCards(deckId, cardIds) {
            await delay();
            const deck = mockStore.decks.find((item) => item.id === deckId);
            if (!deck) {
                throw new ApiError(404, 'ERR_NOT_FOUND', 'Колода не найдена.');
            }
            if (!Array.isArray(cardIds) || new Set(cardIds).size !== cardIds.length) {
                throw new ApiError(400, 'ERR_VALIDATION', 'Проверьте список карточек.');
            }
            for (const id of cardIds) {
                if (!mockStore.cards.some((card) => card.id === id)) {
                    throw new ApiError(404, 'ERR_NOT_FOUND', 'Карточка не найдена.');
                }
            }
            deck.cardIds = [...cardIds];
            return clone(deck);
        },

        async saveCard(draft, deckIds) {
            await delay();
            if (!draft || !Array.isArray(deckIds) || new Set(deckIds).size !== deckIds.length) {
                throw new ApiError(400, 'ERR_VALIDATION', 'Проверьте данные карточки и выбранные колоды.');
            }
            for (const id of deckIds) {
                if (!mockStore.decks.some((deck) => deck.id === id)) {
                    throw new ApiError(404, 'ERR_NOT_FOUND', 'Колода не найдена.');
                }
            }
            const card = {
                id: newId(),
                topic: draft.topic,
                summary: draft.summary,
                conspect: draft.conspect,
                tasks: [...draft.tasks],
                keywords: [...draft.keywords],
            };
            mockStore.cards.push(card);
            for (const deckId of deckIds) {
                const deck = mockStore.decks.find((item) => item.id === deckId);
                if (deck && !deck.cardIds.includes(card.id)) {
                    deck.cardIds.push(card.id);
                }
            }
            return clone(card);
        },

        async deleteCard(cardId) {
            await delay();
            const index = mockStore.cards.findIndex((card) => card.id === cardId);
            if (index === -1) {
                throw new ApiError(404, 'ERR_NOT_FOUND', 'Карточка не найдена.');
            }
            mockStore.cards.splice(index, 1);
            for (const deck of mockStore.decks) {
                deck.cardIds = deck.cardIds.filter((id) => id !== cardId);
            }
            return null;
        },

        async generateCard(payload) {
            await delay(700);
            const text = typeof payload?.text === 'string' ? payload.text.trim() : '';
            if (!text || [...text].length > MAX_GENERATION_TEXT_LENGTH) {
                throw new ApiError(400, 'ERR_VALIDATION', 'Проверьте обязательные поля, длину и формат значений.');
            }
            const settings = payload.promptSettings || {};
            const preferences = {
                detailLevel: settings.detailLevel || 'brief',
                writingStyle: settings.writingStyle || 'formal',
                outputFormat: settings.outputFormat || 'conspect',
                userPrompt: settings.userPrompt || '',
            };
            if (!['brief', 'detailed'].includes(preferences.detailLevel)
                || !['conversational', 'formal'].includes(preferences.writingStyle)
                || !['conspect', 'qa'].includes(preferences.outputFormat)
                || [...preferences.userPrompt].length > 2000) {
                throw new ApiError(400, 'ERR_VALIDATION', 'Проверьте обязательные поля, длину и формат значений.');
            }

            const conspect = preferences.outputFormat === 'qa'
                ? 'Вопрос: Как вода попадает в атмосферу?\nОтвет: Под действием тепла вода испаряется с поверхности водоёмов.\n\nВопрос: Что происходит при охлаждении пара?\nОтвет: Пар конденсируется, и выпадают осадки.'
                : 'Под действием тепла вода испаряется с поверхности водоёмов. Пар поднимается вверх, охлаждается и конденсируется в капли, из которых образуются облака. Затем осадки возвращают воду на землю и в водоёмы.';

            return {
                topic: 'Круговорот воды в природе',
                summary: 'Вода переходит из одного агрегатного состояния в другое под действием тепла и холода.',
                conspect,
                tasks: [],
                keywords: ['испарение', 'конденсация', 'осадки'],
            };
        },
    };

    // ---------- HTTP-клиент ----------
    async function readApiResponse(response) {
        const text = await response.text();
        let data = null;
        if (text) {
            try {
                data = JSON.parse(text);
            } catch {
                data = null;
            }
        }
        if (!response.ok) {
            const code = data && typeof data.error === 'string' ? data.error : 'ERR_INTERNAL';
            const message = data && typeof data.message === 'string'
                ? data.message
                : `Ошибка запроса (${response.status}).`;
            throw new ApiError(response.status, code, message);
        }
        return data;
    }

    async function requestJson(url, { method = 'GET', body } = {}) {
        let response;
        try {
            response = await fetch(url, {
                method,
                headers: body !== undefined ? { 'Content-Type': 'application/json' } : undefined,
                body: body !== undefined ? JSON.stringify(body) : undefined,
            });
        } catch {
            throw new ApiError(0, 'ERR_NETWORK', 'Сервер недоступен. Проверьте подключение и попробуйте ещё раз.');
        }
        return readApiResponse(response);
    }

    async function parseFileRequest(file) {
        const formData = new FormData();
        formData.append('file', file);
        let response;
        try {
            response = await fetch('/api/parse', { method: 'POST', body: formData });
        } catch {
            throw new ApiError(0, 'ERR_NETWORK', 'Не удалось отправить файл. Проверьте подключение к серверу.');
        }
        return readApiResponse(response);
    }

    const api = {
        getLibrary: (filters = {}) => {
            const params = new URLSearchParams();
            if (filters.q && filters.q.trim()) params.set('q', filters.q.trim());
            if (filters.deckId) params.set('deckId', filters.deckId);
            if (filters.keyword && filters.keyword.trim()) params.set('keyword', filters.keyword.trim());
            const query = params.toString();
            const url = query ? `/api/v1/library?${query}` : '/api/v1/library';
            return useMock ? mock.getLibrary(filters) : requestJson(url);
        },
        createDeck: (name) => (useMock
            ? mock.createDeck(name)
            : requestJson('/api/v1/decks', { method: 'POST', body: { name } })),
        deleteDeck: (deckId) => (useMock
            ? mock.deleteDeck(deckId)
            : requestJson(`/api/v1/decks/${encodeURIComponent(deckId)}`, { method: 'DELETE' })),
        replaceDeckCards: (deckId, cardIds) => (useMock
            ? mock.replaceDeckCards(deckId, cardIds)
            : requestJson(`/api/v1/decks/${encodeURIComponent(deckId)}/cards`, { method: 'PUT', body: { cardIds } })),
        saveCard: (draft, deckIds) => (useMock
            ? mock.saveCard(draft, deckIds)
            : requestJson('/api/v1/cards', { method: 'POST', body: { draft, deckIds } })),
        deleteCard: (cardId) => (useMock
            ? mock.deleteCard(cardId)
            : requestJson(`/api/v1/cards/${encodeURIComponent(cardId)}`, { method: 'DELETE' })),
        generateCard: (payload) => (useMock
            ? mock.generateCard(payload)
            : requestJson('/api/v1/generate', { method: 'POST', body: payload })),
        parseFile: parseFileRequest,
    };

    // ---------- Состояние ----------
    const state = {
        library: { decks: [], cards: [], keywords: [] },
        visibleCards: [],
        libraryFilters: { query: '', deckId: '', keyword: '' },
        deckFilters: { query: '', keyword: '' },
        libraryRequestId: 0,
        libraryLoaded: false,
        loadingLibrary: false,
        libraryError: '',
        currentView: 'home',
        currentDeckId: null,
        currentCardId: null,
        cardReturn: null,
        generate: {
            file: null,
            extractedText: '',
            parsing: false,
            parseError: '',
            generating: false,
            generationError: '',
            draft: null,
            selectedDeckIds: new Set(),
            saving: false,
            saveError: '',
            saved: false,
            savedCard: null,
        },
    };

    const $ = (id) => document.getElementById(id);

    function el(tag, className, text) {
        const node = document.createElement(tag);
        if (className) {
            node.className = className;
        }
        if (text !== undefined) {
            node.textContent = text;
        }
        return node;
    }

    function createButton(label, className, onClick, options = {}) {
        const button = el('button', className, label);
        button.type = 'button';
        if (options.disabled) {
            button.disabled = true;
        }
        if (options.title) {
            button.title = options.title;
        }
        if (options.ariaLabel) {
            button.setAttribute('aria-label', options.ariaLabel);
        }
        button.addEventListener('click', onClick);
        return button;
    }

    function emptyBox(text) {
        return el('div', 'state-empty', text);
    }

    function loadingBox(text = 'Загрузка...') {
        return el('div', 'state-loading', text);
    }

    function errorBox(message, retryFn) {
        const box = el('div', 'state-error');
        box.append(el('p', '', message));
        if (retryFn) {
            const button = createButton('Повторить', 'btn-secondary', retryFn);
            button.style.marginTop = '0.5rem';
            box.append(button);
        }
        return box;
    }

    function filterEmptyBox(message, onReset) {
        const box = el('div', 'state-empty');
        box.append(el('p', '', message));
        box.append(createButton('Сбросить фильтр', 'btn-secondary', onReset));
        return box;
    }

    function hasLibraryFilters() {
        const filters = state.libraryFilters;
        return Boolean(filters.query.trim() || filters.deckId || filters.keyword.trim());
    }

    function hasDeckFilters() {
        const filters = state.deckFilters;
        return Boolean(filters.query.trim() || filters.keyword.trim());
    }

    function setSelectOptions(select, options, value) {
        const currentValues = Array.from(select.options).map((option) => option.value);
        const nextValues = options.map((option) => option.value);
        const changed = currentValues.length !== nextValues.length
            || currentValues.some((item, index) => item !== nextValues[index]);
        if (changed) {
            select.replaceChildren();
            for (const option of options) {
                const node = document.createElement('option');
                node.value = option.value;
                node.textContent = option.label;
                select.append(node);
            }
        }
        select.value = options.some((option) => option.value === value) ? value : '';
    }

    function renderHomeFilters() {
        const filters = state.libraryFilters;
        const searchInput = $('librarySearch');
        if (searchInput.value !== filters.query) {
            searchInput.value = filters.query;
        }

        if (filters.deckId && !state.library.decks.some((deck) => deck.id === filters.deckId)) {
            filters.deckId = '';
        }
        const deckOptions = [
            { value: '', label: 'Все колоды' },
            ...state.library.decks.map((deck) => ({ value: deck.id, label: deck.name })),
        ];
        setSelectOptions($('libraryDeckFilter'), deckOptions, filters.deckId);

        const matchedKeyword = state.library.keywords.find(
            (keyword) => keyword.toLowerCase() === filters.keyword.toLowerCase());
        if (filters.keyword && !matchedKeyword) {
            filters.keyword = '';
        } else if (matchedKeyword) {
            filters.keyword = matchedKeyword;
        }
        const keywordOptions = [
            { value: '', label: 'Все ключевые слова' },
            ...state.library.keywords.map((keyword) => ({ value: keyword, label: keyword })),
        ];
        setSelectOptions($('libraryKeywordFilter'), keywordOptions, filters.keyword);

        $('libraryResetFilters').hidden = !hasLibraryFilters();
    }

    function renderDeckFilters(deck) {
        const filters = state.deckFilters;
        const searchInput = $('deckSearch');
        if (searchInput.value !== filters.query) {
            searchInput.value = filters.query;
        }

        const deckCards = deck ? deck.cardIds.map(getCard).filter(Boolean) : [];
        const keywords = collectKeywords(deckCards);
        const matchedKeyword = keywords.find(
            (keyword) => keyword.toLowerCase() === filters.keyword.toLowerCase());
        if (filters.keyword && !matchedKeyword) {
            filters.keyword = '';
        } else if (matchedKeyword) {
            filters.keyword = matchedKeyword;
        }
        const keywordOptions = [
            { value: '', label: 'Все ключевые слова' },
            ...keywords.map((keyword) => ({ value: keyword, label: keyword })),
        ];
        setSelectOptions($('deckKeywordFilter'), keywordOptions, filters.keyword);

        $('deckResetFilters').hidden = !hasDeckFilters();
    }

    let searchDebounceTimer = null;
    function scheduleLibraryReload() {
        clearTimeout(searchDebounceTimer);
        searchDebounceTimer = setTimeout(() => {
            loadLibrary({ silent: true });
        }, 250);
    }

    function resetLibraryFilters() {
        state.libraryFilters = { query: '', deckId: '', keyword: '' };
        renderHomeFilters();
        loadLibrary({ silent: true });
    }

    function resetDeckFilters() {
        state.deckFilters = { query: '', keyword: '' };
        renderDeckFilters(getDeck(state.currentDeckId));
        loadLibrary({ silent: true });
    }

    let toastTimer = null;
    function showToast(message, type = 'info') {
        const toast = $('toast');
        toast.textContent = message;
        toast.className = `toast ${type}`;
        toast.hidden = false;
        clearTimeout(toastTimer);
        toastTimer = setTimeout(() => {
            toast.hidden = true;
        }, 4000);
    }

    function getDeck(deckId) {
        return state.library.decks.find((deck) => deck.id === deckId) || null;
    }

    function getCard(cardId) {
        return state.library.cards.find((card) => card.id === cardId) || null;
    }

    function replaceDeck(updatedDeck) {
        const index = state.library.decks.findIndex((deck) => deck.id === updatedDeck.id);
        if (index >= 0) {
            state.library.decks[index] = updatedDeck;
        } else {
            state.library.decks.push(updatedDeck);
        }
    }

    // PUT replaces the full deck membership. Queue writes so each update uses the latest confirmed state.
    let pendingLibraryChange = Promise.resolve();

    function queueLibraryChange(change) {
        const result = pendingLibraryChange.then(change);
        pendingLibraryChange = result.catch(() => {});
        return result;
    }

    function changeDeckCards(deckId, update) {
        return queueLibraryChange(async () => {
            const deck = getDeck(deckId);
            if (!deck) throw new Error('Колода не найдена.');

            const updatedDeck = await api.replaceDeckCards(deckId, update(deck.cardIds));
            replaceDeck(updatedDeck);
        });
    }

    function pluralCards(count) {
        const mod10 = count % 10;
        const mod100 = count % 100;
        if (mod10 === 1 && mod100 !== 11) return 'карточка';
        if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return 'карточки';
        return 'карточек';
    }

    // ---------- Модальные окна ----------
    function openModal({
        title,
        body,
        confirmLabel = 'Подтвердить',
        cancelLabel = 'Отмена',
        danger = false,
        confirmDisabled = false,
        onOpen,
        onConfirm,
    }) {
        const root = $('modalRoot');
        let isBusy = false;
        let isConfirmDisabled = Boolean(confirmDisabled);

        root.hidden = false;
        root.replaceChildren();

        const backdrop = el('div', 'modal-backdrop');
        const dialog = el('div', 'modal');
        dialog.setAttribute('role', 'dialog');
        dialog.setAttribute('aria-modal', 'true');

        const header = el('div', 'modal-header');
        header.append(el('h3', '', title));
        const closeBtn = createButton('×', 'modal-close', () => {
            if (!isBusy) close();
        }, { ariaLabel: 'Закрыть' });
        header.append(closeBtn);

        const bodyWrap = el('div', 'modal-body');
        if (body) {
            bodyWrap.append(body);
        }
        const errorEl = el('div', 'state-error');
        errorEl.hidden = true;
        bodyWrap.append(errorEl);

        const footer = el('div', 'modal-footer');
        const cancelBtn = createButton(cancelLabel, 'btn-secondary', () => {
            if (!isBusy) close();
        });
        const confirmBtn = createButton(confirmLabel, danger ? 'btn-danger' : 'btn-primary', handleConfirm, {
            disabled: isConfirmDisabled,
        });
        footer.append(cancelBtn, confirmBtn);
        dialog.append(header, bodyWrap, footer);
        backdrop.append(dialog);
        root.append(backdrop);

        function setBusy(busy) {
            isBusy = busy;
            confirmBtn.disabled = busy || isConfirmDisabled;
            cancelBtn.disabled = busy;
            closeBtn.disabled = busy;
            confirmBtn.textContent = busy ? 'Выполняется...' : confirmLabel;
        }

        function setConfirmDisabled(disabled) {
            isConfirmDisabled = Boolean(disabled);
            confirmBtn.disabled = isBusy || isConfirmDisabled;
        }

        function showError(message) {
            errorEl.textContent = message || '';
            errorEl.hidden = !message;
        }

        function close() {
            root.hidden = true;
            root.replaceChildren();
            document.removeEventListener('keydown', onKeyDown);
        }

        function onKeyDown(event) {
            if (event.key === 'Escape' && !isBusy) {
                close();
            }
        }

        async function handleConfirm() {
            if (isBusy || isConfirmDisabled) return;
            showError('');
            setBusy(true);
            try {
                const keepOpen = await onConfirm(modalApi);
                if (keepOpen !== true) {
                    close();
                } else {
                    setBusy(false);
                }
            } catch (err) {
                setBusy(false);
                showError(err && err.message ? err.message : 'Не удалось выполнить операцию.');
            }
        }

        const modalApi = { close, showError, setBusy, setConfirmDisabled, confirmButton: confirmBtn };

        document.addEventListener('keydown', onKeyDown);
        backdrop.addEventListener('click', (event) => {
            if (event.target === backdrop && !isBusy) {
                close();
            }
        });

        if (onOpen) {
            onOpen(modalApi);
        }
        const focusTarget = dialog.querySelector('input, textarea, select, button.btn-primary, button.btn-danger');
        if (focusTarget) {
            focusTarget.focus();
        }
        return modalApi;
    }

    function openCreateDeckModal() {
        const input = document.createElement('input');
        input.type = 'text';
        input.id = 'deckNameInput';
        input.className = 'text-input';
        input.maxLength = 100;
        input.placeholder = 'Например: География';

        const label = el('label', 'field-label', 'Название колоды');
        label.htmlFor = 'deckNameInput';
        const wrapper = el('div', 'field');
        wrapper.append(label, input);

        openModal({
            title: 'Создать колоду',
            body: wrapper,
            confirmLabel: 'Создать',
            onOpen: (modal) => {
                input.addEventListener('keydown', (event) => {
                    if (event.key === 'Enter') {
                        event.preventDefault();
                        modal.confirmButton.click();
                    }
                });
                setTimeout(() => input.focus(), 0);
            },
            onConfirm: async () => {
                const name = input.value.trim();
                if (!name) {
                    throw new Error('Введите название колоды.');
                }
                if ([...name].length > 100) {
                    throw new Error('Название колоды не должно превышать 100 символов.');
                }
                const deck = await api.createDeck(name);
                state.library.decks.push(deck);
                showToast(`Колода «${deck.name}» создана`, 'success');
                if (state.currentView === 'home') {
                    renderHome();
                } else if (state.currentView === 'generate') {
                    renderDraftPreview();
                }
            },
        });
    }

    function openDeleteDeckModal(deckId) {
        const deck = getDeck(deckId);
        if (!deck) return;

        openModal({
            title: 'Удалить колоду',
            body: el('p', '', 'Удалить колоду? Карточки останутся в библиотеке.'),
            confirmLabel: 'Удалить',
            cancelLabel: 'Отмена',
            danger: true,
            onConfirm: () => queueLibraryChange(async () => {
                await api.deleteDeck(deckId);
                state.library.decks = state.library.decks.filter((item) => item.id !== deckId);
                state.generate.selectedDeckIds.delete(deckId);
                if (state.libraryFilters.deckId === deckId) {
                    state.libraryFilters.deckId = '';
                }
                showToast(`Колода «${deck.name}» удалена`, 'success');
                if (state.currentView === 'deck' && state.currentDeckId === deckId) {
                    await navigateHome();
                } else if (state.currentView === 'home') {
                    if (hasLibraryFilters()) {
                        await loadLibrary({ silent: true });
                    } else {
                        state.visibleCards = state.library.cards;
                        renderHome();
                    }
                } else if (state.currentView === 'generate') {
                    renderDraftPreview();
                }
            }),
        });
    }

    function openDeleteCardModal(cardId) {
        const card = getCard(cardId);
        if (!card) return;

        openModal({
            title: 'Уничтожить карточку',
            body: el('p', '', 'Вы уверены, что хотите уничтожить карточку? Это действие нельзя отменить'),
            confirmLabel: 'Уничтожить',
            cancelLabel: 'Отмена',
            danger: true,
            onConfirm: () => queueLibraryChange(async () => {
                await api.deleteCard(cardId);
                state.library.cards = state.library.cards.filter((item) => item.id !== cardId);
                state.visibleCards = state.visibleCards.filter((item) => item.id !== cardId);
                state.library.keywords = collectKeywords(state.library.cards);
                for (const deck of state.library.decks) {
                    deck.cardIds = deck.cardIds.filter((id) => id !== cardId);
                }
                showToast(`Карточка «${card.topic}» уничтожена`, 'success');
                navigateHome();
            }),
        });
    }

    function openAddCardsModal() {
        const deck = getDeck(state.currentDeckId);
        if (!deck) return;

        const existing = new Set(deck.cardIds);
        const body = el('div');
        body.append(el('p', 'muted', 'Отметьте карточки, которые нужно добавить в конец колоды.'));
        const checkboxes = [];

        if (!state.library.cards.length) {
            body.append(emptyBox('В библиотеке пока нет карточек. Сначала сгенерируйте и сохраните карточку.'));
        } else {
            const list = el('div', 'check-card-list');
            for (const card of state.library.cards) {
                const row = el('label', 'check-card-row');
                const checkbox = document.createElement('input');
                checkbox.type = 'checkbox';
                checkbox.value = card.id;
                const inDeck = existing.has(card.id);
                if (inDeck) {
                    checkbox.disabled = true;
                    checkbox.checked = true;
                    row.classList.add('already-in-deck');
                } else {
                    checkboxes.push(checkbox);
                }
                const text = el('span', 'check-card-text');
                text.append(el('strong', '', card.topic));
                if (card.summary) {
                    text.append(el('span', 'muted', card.summary));
                }
                row.append(checkbox, text);
                if (inDeck) {
                    row.append(el('span', 'badge', 'Уже в колоде'));
                }
                list.append(row);
            }
            body.append(list);
        }

        openModal({
            title: 'Добавить карточку в колоду',
            body,
            confirmLabel: 'Добавить выбранные',
            confirmDisabled: true,
            onOpen: (modal) => {
                const update = () => {
                    modal.setConfirmDisabled(checkboxes.every((checkbox) => !checkbox.checked));
                };
                checkboxes.forEach((checkbox) => checkbox.addEventListener('change', update));
                update();
            },
            onConfirm: async () => {
                const selected = checkboxes.filter((checkbox) => checkbox.checked).map((checkbox) => checkbox.value);
                if (!selected.length) {
                    throw new Error('Выберите хотя бы одну карточку.');
                }
                await changeDeckCards(deck.id, (cardIds) => [
                    ...cardIds, ...selected.filter((id) => !cardIds.includes(id)),
                ]);
                showToast('Карточки добавлены в колоду', 'success');
                if (state.currentView === 'deck') {
                    if (hasDeckFilters()) {
                        await loadLibrary({ silent: true });
                    } else {
                        renderDeckView();
                    }
                }
                if (state.generate.draft) {
                    renderDraftPreview();
                }
            },
        });
    }

    // ---------- Навигация ----------
    function showSection(viewId) {
        document.querySelectorAll('.view').forEach((view) => {
            view.classList.toggle('active', view.id === viewId);
        });
        document.querySelectorAll('.nav-btn').forEach((btn) => {
            const isHomeGroup = viewId === 'home-view' || viewId === 'deck-view' || viewId === 'card-view';
            const active = (btn.dataset.target === 'home' && isHomeGroup)
                || (btn.dataset.target === 'generate' && viewId === 'generate-view');
            btn.classList.toggle('active', active);
        });
    }

    function setView(viewName) {
        state.currentView = viewName;
        if (viewName === 'home') {
            showSection('home-view');
            renderHome();
        } else if (viewName === 'generate') {
            showSection('generate-view');
            renderGenerateUI();
        } else if (viewName === 'deck') {
            showSection('deck-view');
            renderDeckView();
        } else if (viewName === 'card') {
            showSection('card-view');
            renderCardView();
        }
    }

    async function navigateHome() {
        state.currentDeckId = null;
        state.currentCardId = null;
        setView('home');
        if (!state.libraryLoaded && !state.loadingLibrary) {
            await loadLibrary();
        } else if (state.libraryLoaded && hasLibraryFilters()) {
            await loadLibrary({ silent: true });
        } else if (state.libraryLoaded) {
            state.visibleCards = state.library.cards;
            renderHome();
        }
    }

    async function openGenerateView() {
        setView('generate');
        if (!state.libraryLoaded && !state.loadingLibrary) {
            await loadLibrary();
        } else {
            renderDraftPreview();
        }
    }

    function openDeck(deckId) {
        if (!getDeck(deckId)) {
            showToast('Колода не найдена.', 'error');
            return;
        }
        state.currentDeckId = deckId;
        state.currentCardId = null;
        state.deckFilters = { query: '', keyword: '' };
        setView('deck');
    }

    function openCard(cardId, returnTo) {
        if (!getCard(cardId)) {
            showToast('Карточка не найдена.', 'error');
            return;
        }
        state.currentCardId = cardId;
        state.cardReturn = returnTo || { view: 'home' };
        setView('card');
    }

    function backFromCard() {
        const returnTo = state.cardReturn;
        state.currentCardId = null;
        if (returnTo && returnTo.view === 'deck' && getDeck(returnTo.deckId)) {
            state.currentDeckId = returnTo.deckId;
            setView('deck');
        } else {
            navigateHome();
        }
    }

    // ---------- Загрузка библиотеки и рендер главной ----------
    function currentLibraryRequest() {
        if (state.currentView === 'deck' && state.currentDeckId) {
            return {
                deckId: state.currentDeckId,
                q: state.deckFilters.query,
                keyword: state.deckFilters.keyword,
            };
        }
        return {
            q: state.libraryFilters.query,
            deckId: state.libraryFilters.deckId,
            keyword: state.libraryFilters.keyword,
        };
    }

    function hasActiveRequestFilters(filters) {
        return Boolean(
            (filters.q && filters.q.trim())
            || filters.deckId
            || (filters.keyword && filters.keyword.trim()),
        );
    }

    async function loadLibrary({ silent = false } = {}) {
        const requestId = ++state.libraryRequestId;
        const filters = currentLibraryRequest();
        const filtered = hasActiveRequestFilters(filters);
        state.loadingLibrary = true;
        if (!silent) {
            state.libraryError = '';
        }
        if (state.currentView === 'home') {
            renderHome();
        }

        try {
            const library = await api.getLibrary(filters);
            if (requestId !== state.libraryRequestId) return;
            state.library.decks = Array.isArray(library?.decks) ? library.decks : [];
            state.library.keywords = Array.isArray(library?.keywords) ? library.keywords : [];
            state.visibleCards = Array.isArray(library?.cards) ? library.cards : [];
            if (!filtered) {
                state.library.cards = state.visibleCards;
            }
            state.libraryLoaded = true;
            state.libraryError = '';
        } catch (err) {
            if (requestId !== state.libraryRequestId) return;
            const message = err && err.message ? err.message : 'Не удалось загрузить библиотеку.';
            state.libraryError = message;
            if (state.libraryLoaded) {
                showToast(message, 'error');
            }
        } finally {
            if (requestId === state.libraryRequestId) {
                state.loadingLibrary = false;
            }
        }

        if (requestId !== state.libraryRequestId) return;

        if (state.currentView === 'home') {
            renderHome();
        } else if (state.currentView === 'deck') {
            renderDeckView();
        } else if (state.currentView === 'generate') {
            renderDraftPreview();
        }
    }

    function createDeckItem(deck) {
        const item = el('article', 'item-card deck-card');
        const info = el('div', 'item-info');
        info.append(
            el('h3', '', deck.name),
            el('p', 'muted', `${deck.cardIds.length} ${pluralCards(deck.cardIds.length)}`),
        );
        const actions = el('div', 'item-actions');
        actions.append(
            createButton('Открыть', 'btn-secondary', () => openDeck(deck.id)),
            createButton('Удалить', 'btn-danger-ghost', () => openDeleteDeckModal(deck.id)),
        );
        item.append(info, actions);
        return item;
    }

    function createLibraryCardItem(card) {
        const item = el('article', 'item-card');
        const info = el('div', 'item-info');
        info.append(el('h3', '', card.topic), el('p', 'muted', card.summary || ''));
        if (Array.isArray(card.keywords) && card.keywords.length) {
            const chips = el('div', 'keyword-chips');
            card.keywords.slice(0, 5).forEach((keyword) => chips.append(el('span', 'chip', keyword)));
            info.append(chips);
        }
        const actions = el('div', 'item-actions');
        actions.append(createButton('Открыть', 'btn-secondary', () => openCard(card.id, { view: 'home' })));
        item.append(info, actions);
        return item;
    }

    function renderHome() {
        const decksEl = $('decksContainer');
        const cardsEl = $('cardsContainer');
        renderHomeFilters();

        if (state.loadingLibrary && !state.libraryLoaded) {
            decksEl.replaceChildren(loadingBox('Загрузка колод...'));
            cardsEl.replaceChildren();
            $('libraryResultsCount').textContent = '';
            return;
        }

        if (state.libraryError && !state.libraryLoaded) {
            decksEl.replaceChildren(errorBox(state.libraryError, () => loadLibrary()));
            cardsEl.replaceChildren();
            $('libraryResultsCount').textContent = '';
            return;
        }

        decksEl.replaceChildren();
        if (!state.library.decks.length) {
            decksEl.append(emptyBox('Колод пока нет. Создайте первую колоду, чтобы организовать карточки по темам.'));
        } else {
            const grid = el('div', 'card-grid');
            for (const deck of state.library.decks) {
                grid.append(createDeckItem(deck));
            }
            decksEl.append(grid);
        }

        const active = hasLibraryFilters();
        $('libraryResultsCount').textContent = active
            ? `Найдено: ${state.visibleCards.length} из ${state.library.cards.length}`
            : '';

        cardsEl.replaceChildren();
        if (!state.library.cards.length) {
            cardsEl.append(emptyBox('В библиотеке пока нет карточек. Загрузите материал и сгенерируйте первую карточку.'));
        } else if (active && !state.visibleCards.length) {
            cardsEl.append(filterEmptyBox(
                'Карточки не найдены. Измените запрос или сбросьте фильтры.',
                resetLibraryFilters,
            ));
        } else {
            const list = el('div', 'item-list');
            for (const card of state.visibleCards) {
                list.append(createLibraryCardItem(card));
            }
            cardsEl.append(list);
        }
    }

    // ---------- Экран колоды ----------
    function renderDeckView() {
        const deck = getDeck(state.currentDeckId);
        if (!deck) {
            state.currentView = 'home';
            state.currentDeckId = null;
            setView('home');
            return;
        }

        renderDeckFilters(deck);
        $('deckTitle').textContent = deck.name;

        const deckCards = deck.cardIds.map(getCard).filter(Boolean);
        const active = hasDeckFilters();
        const visibleIds = new Set(state.visibleCards.map((card) => card.id));
        const filteredCards = active
            ? deckCards.filter((card) => visibleIds.has(card.id))
            : deckCards;

        $('deckMeta').textContent = active
            ? `${filteredCards.length} из ${deck.cardIds.length} ${pluralCards(deck.cardIds.length)}`
            : `${deck.cardIds.length} ${pluralCards(deck.cardIds.length)}`;
        $('deckResultsCount').textContent = active
            ? `Найдено: ${filteredCards.length} из ${deck.cardIds.length}`
            : '';

        const container = $('deckCardsContainer');
        container.replaceChildren();

        if (!deck.cardIds.length) {
            container.append(emptyBox('В колоде пока нет карточек. Нажмите «Добавить карточку», чтобы выбрать их из библиотеки.'));
            return;
        }

        if (active && !filteredCards.length) {
            container.append(filterEmptyBox(
                'Карточки не найдены. Измените запрос или сбросьте фильтры.',
                resetDeckFilters,
            ));
            return;
        }

        const list = el('div', 'item-list');
        for (const card of filteredCards) {
            const item = el('article', 'item-card');
            const info = el('div', 'item-info');
            info.append(el('h3', '', card.topic), el('p', 'muted', card.summary || ''));
            if (Array.isArray(card.keywords) && card.keywords.length) {
                const chips = el('div', 'keyword-chips');
                card.keywords.slice(0, 5).forEach((keyword) => chips.append(el('span', 'chip', keyword)));
                info.append(chips);
            }

            const actions = el('div', 'item-actions');
            actions.append(createButton('Открыть', 'btn-secondary', () => openCard(card.id, { view: 'deck', deckId: deck.id })));
            const removeBtn = createButton('Убрать из колоды', 'btn-danger-ghost', () => {
                removeCardFromDeck(deck.id, card.id, removeBtn);
            });
            actions.append(removeBtn);
            item.append(info, actions);
            list.append(item);
        }
        container.append(list);
    }

    async function removeCardFromDeck(deckId, cardId, button) {
        if (button) button.disabled = true;
        try {
            await changeDeckCards(deckId, (cardIds) => cardIds.filter((id) => id !== cardId));
            showToast('Карточка убрана из колоды', 'success');
            if (state.currentView === 'deck') {
                renderDeckView();
            }
            if (state.generate.draft) {
                renderDraftPreview();
            }
        } catch (err) {
            if (button) button.disabled = false;
            showToast(err && err.message ? err.message : 'Не удалось убрать карточку из колоды.', 'error');
        }
    }

    // ---------- Экран карточки ----------
    function cardTextTitle(text) {
        return text?.startsWith('Вопрос: ') ? 'Вопрос-ответ' : 'Конспект';
    }

    function renderCardView() {
        const card = getCard(state.currentCardId);
        if (!card) {
            state.currentView = 'home';
            state.currentCardId = null;
            setView('home');
            return;
        }

        const backBtn = $('cardBackBtn');
        backBtn.textContent = state.cardReturn?.view === 'deck' ? '← Назад к колоде' : '← Назад к главной';

        const container = $('cardDetailContainer');
        container.replaceChildren();

        const header = el('div', 'view-header');
        header.append(el('h2', '', card.topic));
        header.append(createButton('Уничтожить карточку', 'btn-danger', () => openDeleteCardModal(card.id)));
        container.append(header);

        const addSection = (title, content) => {
            const section = el('section', 'detail-section');
            section.append(el('h3', '', title), content);
            container.append(section);
        };

        addSection('Summary', el('p', 'detail-text', card.summary || '—'));
        addSection(cardTextTitle(card.conspect), el('div', 'detail-text pre-wrap', card.conspect || '—'));

        if (Array.isArray(card.keywords) && card.keywords.length) {
            const chips = el('div', 'keyword-chips');
            card.keywords.forEach((keyword) => chips.append(el('span', 'chip', keyword)));
            addSection('Ключевые слова', chips);
        } else {
            addSection('Ключевые слова', el('p', 'muted', 'Ключевые слова не указаны'));
        }
    }

    // ---------- Экран генерации ----------
    function getCheckedValue(name) {
        const input = document.querySelector(`input[name="${name}"]:checked`);
        return input ? input.value : '';
    }

    function collectSettings() {
        return {
            detailLevel: getCheckedValue('detailLevel'),
            writingStyle: getCheckedValue('writingStyle'),
            outputFormat: getCheckedValue('outputFormat'),
            userPrompt: $('userPrompt').value,
        };
    }

    function updatePromptCounter() {
        $('promptCounter').textContent = String($('userPrompt').value.length);
    }

    function renderGenerateUI() {
        const g = state.generate;

        $('fileName').textContent = g.file
            ? `Выбран: ${g.file.name} (${(g.file.size / 1024 / 1024).toFixed(2)} Мб)`
            : 'Файл не выбран';
        $('clearFileBtn').hidden = !g.file || g.parsing || g.generating || g.saving;
        $('parseBtn').disabled = !g.file || g.parsing || g.generating || g.saving;
        $('parseLoading').hidden = !g.parsing;

        const parseError = $('parseError');
        parseError.hidden = !g.parseError;
        parseError.textContent = g.parseError || '';

        const extractedPanel = $('extractedPanel');
        extractedPanel.hidden = !g.extractedText;
        $('textContent').textContent = g.extractedText;
        const textLength = g.extractedText ? [...g.extractedText].length : 0;
        $('textLength').textContent = textLength ? `${textLength} символов` : '';
        const limitWarning = $('textLimitWarning');
        const isOverLimit = textLength > MAX_GENERATION_TEXT_LENGTH;
        limitWarning.hidden = !isOverLimit;
        limitWarning.textContent = isOverLimit
            ? `Текст длиннее ${MAX_GENERATION_TEXT_LENGTH.toLocaleString('ru-RU')} символов: для генерации будет использована первая часть текста (${MAX_GENERATION_TEXT_LENGTH.toLocaleString('ru-RU')} символов).`
            : '';

        const generateBtn = $('generateBtn');
        generateBtn.disabled = !g.extractedText || g.parsing || g.generating || g.saving;
        generateBtn.textContent = g.generating ? 'Генерация...' : 'Сгенерировать карточку';

        $('generationLoading').hidden = !g.generating;

        const generationError = $('generationError');
        generationError.hidden = !g.generationError;
        $('generationErrorText').textContent = g.generationError || '';
        $('retryGenerateBtn').disabled = g.generating || g.parsing || g.saving;

        renderDraftPreview();
    }

    function resetGenerateResult() {
        const g = state.generate;
        g.extractedText = '';
        g.parseError = '';
        g.generationError = '';
        g.draft = null;
        g.selectedDeckIds = new Set();
        g.saving = false;
        g.saveError = '';
        g.saved = false;
        g.savedCard = null;
    }

    function handleFileSelection(file) {
        const g = state.generate;
        if (g.parsing || g.generating || g.saving) {
            showToast('Дождитесь завершения текущей операции.', 'error');
            return;
        }

        const name = file && typeof file.name === 'string' ? file.name : '';
        const dotIndex = name.lastIndexOf('.');
        const extension = dotIndex >= 0 ? name.slice(dotIndex).toLowerCase() : '';
        if (!['.pdf', '.txt'].includes(extension)) {
            g.file = null;
            resetGenerateResult();
            g.parseError = 'Поддерживаются только файлы PDF и TXT.';
            $('fileInput').value = '';
            renderGenerateUI();
            return;
        }

        if (file.size > 25 * 1024 * 1024) {
            g.file = null;
            resetGenerateResult();
            g.parseError = 'Файл больше 25 Мб.';
            $('fileInput').value = '';
            renderGenerateUI();
            return;
        }

        g.file = file;
        g.parsing = false;
        resetGenerateResult();
        $('fileInput').value = '';
        renderGenerateUI();
    }

    function clearSelectedFile() {
        const g = state.generate;
        if (g.parsing || g.generating || g.saving) return;
        g.file = null;
        resetGenerateResult();
        $('fileInput').value = '';
        renderGenerateUI();
    }

    async function handleParse() {
        const g = state.generate;
        if (!g.file || g.parsing || g.generating || g.saving) return;

        g.parsing = true;
        g.parseError = '';
        g.extractedText = '';
        g.generationError = '';
        g.draft = null;
        g.selectedDeckIds = new Set();
        g.saveError = '';
        g.saved = false;
        g.savedCard = null;
        renderGenerateUI();

        try {
            const data = await api.parseFile(g.file);
            const text = typeof data?.text === 'string' ? data.text : '';
            if (!text) {
                throw new ApiError(400, 'ERR_NO_TEXT', 'Не удалось извлечь текст из файла.');
            }
            g.extractedText = text;
        } catch (err) {
            g.parseError = err && err.message ? err.message : 'Не удалось извлечь текст из файла.';
        } finally {
            g.parsing = false;
            renderGenerateUI();
        }
    }

    async function handleGenerate() {
        const g = state.generate;
        if (!g.extractedText || g.generating || g.parsing || g.saving) return;

        g.generating = true;
        g.generationError = '';
        g.draft = null;
        g.saveError = '';
        g.saved = false;
        g.savedCard = null;
        renderGenerateUI();

        try {
            const textCharacters = [...g.extractedText];
            const textForGeneration = textCharacters.length > MAX_GENERATION_TEXT_LENGTH
                ? textCharacters.slice(0, MAX_GENERATION_TEXT_LENGTH).join('')
                : g.extractedText;
            const payload = {
                text: textForGeneration,
                promptSettings: collectSettings(),
            };
            g.draft = await api.generateCard(payload);
            g.selectedDeckIds = new Set();
        } catch (err) {
            g.generationError = err && err.message
                ? err.message
                : 'Не удалось сгенерировать карточку. Попробуйте ещё раз.';
        } finally {
            g.generating = false;
            renderGenerateUI();
            if (g.draft) {
                const preview = $('draftPreview');
                if (!preview.hidden) {
                    preview.scrollIntoView({ behavior: 'smooth', block: 'start' });
                }
            }
        }
    }

    function renderDraftPreview() {
        const preview = $('draftPreview');
        const g = state.generate;
        if (!g.draft) {
            preview.hidden = true;
            preview.replaceChildren();
            return;
        }

        preview.hidden = false;
        preview.replaceChildren();

        const header = el('div', 'draft-header');
        header.append(
            el('h2', '', 'Черновик карточки'),
            el('p', 'muted', 'Черновик ещё не сохранён. Проверьте поля и выберите колоды для сохранения.'),
        );
        preview.append(header);

        const createField = (title, value, className) => {
            const section = el('div', 'draft-field');
            section.append(el('h3', '', title));
            const content = el('p', className || 'detail-text');
            content.textContent = value || '—';
            section.append(content);
            return section;
        };

        const fields = el('div', 'draft-fields');
        fields.append(
            createField('Тема', g.draft.topic),
            createField('Summary', g.draft.summary),
        );
        preview.append(fields);
        preview.append(createField(cardTextTitle(g.draft.conspect), g.draft.conspect, 'detail-text pre-wrap'));

        const keywordsSection = el('div', 'draft-field');
        keywordsSection.append(el('h3', '', 'Ключевые слова'));
        if (Array.isArray(g.draft.keywords) && g.draft.keywords.length) {
            const chips = el('div', 'keyword-chips');
            g.draft.keywords.forEach((keyword) => chips.append(el('span', 'chip', keyword)));
            keywordsSection.append(chips);
        } else {
            keywordsSection.append(el('p', 'muted', 'Ключевые слова не указаны'));
        }
        preview.append(keywordsSection);

        const saveSection = el('div', 'save-section');
        saveSection.append(
            el('h3', '', 'Сохранить карточку'),
            el('p', 'muted', 'Выберите одну или несколько колод. Если колоду не выбирать, карточка сохранится только в библиотеку.'),
        );

        const deckChoices = el('div', 'deck-choices');
        if (!state.library.decks.length) {
            deckChoices.append(el('p', 'muted', 'Колод пока нет — карточка сохранится в библиотеку.'));
        } else {
            for (const deck of state.library.decks) {
                const selected = g.selectedDeckIds.has(deck.id);
                const button = createButton(
                    `${deck.name} (${deck.cardIds.length})`,
                    `deck-choice${selected ? ' selected' : ''}`,
                    () => {
                        if (g.saving || g.saved) return;
                        if (g.selectedDeckIds.has(deck.id)) {
                            g.selectedDeckIds.delete(deck.id);
                        } else {
                            g.selectedDeckIds.add(deck.id);
                        }
                        renderDraftPreview();
                    },
                    { disabled: g.saving || g.saved },
                );
                button.setAttribute('aria-pressed', selected ? 'true' : 'false');
                deckChoices.append(button);
            }
        }
        const createDeckBtn = createButton('+ Создать колоду', 'btn-link', () => openCreateDeckModal(), {
            disabled: g.saving || g.saved,
        });
        deckChoices.append(createDeckBtn);
        saveSection.append(deckChoices);

        if (g.saveError) {
            const error = el('div', 'state-error');
            error.textContent = g.saveError;
            saveSection.append(error);
        }

        const actions = el('div', 'save-actions');
        const saveLabel = g.saving ? 'Сохранение...' : g.saved ? 'Карточка сохранена' : 'Сохранить карточку';
        actions.append(createButton(saveLabel, 'btn-primary', handleSaveDraft, {
            disabled: g.saving || g.saved,
        }));
        if (g.saved) {
            actions.append(el('span', 'save-status', 'Карточка добавлена в библиотеку и выбранные колоды.'));
        }
        saveSection.append(actions);
        preview.append(saveSection);
    }

    async function handleSaveDraft() {
        const g = state.generate;
        if (!g.draft || g.parsing || g.generating || g.saving || g.saved) return;

        const draft = g.draft;
        const deckIds = Array.from(g.selectedDeckIds);
        g.saving = true;
        g.saveError = '';
        renderGenerateUI();

        try {
            await queueLibraryChange(async () => {
                const card = await api.saveCard(draft, deckIds);
                if (!state.library.cards.some((item) => item.id === card.id)) {
                    state.library.cards.push(card);
                }
                state.library.keywords = collectKeywords(state.library.cards);
                for (const deckId of deckIds) {
                    const deck = getDeck(deckId);
                    if (deck && !deck.cardIds.includes(card.id)) {
                        deck.cardIds.push(card.id);
                    }
                }
                g.saved = true;
                g.savedCard = card;
            });
            showToast('Карточка сохранена', 'success');
            if (state.currentView === 'home') {
                renderHome();
            } else if (state.currentView === 'deck') {
                renderDeckView();
            }
        } catch (err) {
            g.saveError = err && err.message
                ? err.message
                : 'Не удалось сохранить карточку. Попробуйте ещё раз.';
        } finally {
            g.saving = false;
            renderGenerateUI();
        }
    }

    // ---------- Привязка событий ----------
    function bindEvents() {
        document.querySelectorAll('.nav-btn').forEach((button) => {
            button.addEventListener('click', () => {
                if (button.dataset.target === 'home') {
                    navigateHome();
                } else if (button.dataset.target === 'generate') {
                    openGenerateView();
                }
            });
        });

        $('createDeckBtn').addEventListener('click', openCreateDeckModal);

        $('librarySearch').addEventListener('input', (event) => {
            state.libraryFilters.query = event.target.value;
            renderHomeFilters();
            scheduleLibraryReload();
        });
        $('libraryDeckFilter').addEventListener('change', (event) => {
            state.libraryFilters.deckId = event.target.value;
            renderHomeFilters();
            loadLibrary({ silent: true });
        });
        $('libraryKeywordFilter').addEventListener('change', (event) => {
            state.libraryFilters.keyword = event.target.value;
            renderHomeFilters();
            loadLibrary({ silent: true });
        });
        $('libraryResetFilters').addEventListener('click', resetLibraryFilters);

        $('deckSearch').addEventListener('input', (event) => {
            state.deckFilters.query = event.target.value;
            renderDeckFilters(getDeck(state.currentDeckId));
            scheduleLibraryReload();
        });
        $('deckKeywordFilter').addEventListener('change', (event) => {
            state.deckFilters.keyword = event.target.value;
            renderDeckFilters(getDeck(state.currentDeckId));
            loadLibrary({ silent: true });
        });
        $('deckResetFilters').addEventListener('click', resetDeckFilters);

        $('deckBackBtn').addEventListener('click', navigateHome);
        $('addCardsBtn').addEventListener('click', openAddCardsModal);
        $('deleteDeckBtn').addEventListener('click', () => {
            if (state.currentDeckId) {
                openDeleteDeckModal(state.currentDeckId);
            }
        });

        $('cardBackBtn').addEventListener('click', backFromCard);

        const dropZone = $('dropZone');
        const fileInput = $('fileInput');
        dropZone.addEventListener('click', () => fileInput.click());
        dropZone.addEventListener('keydown', (event) => {
            if (event.key === 'Enter' || event.key === ' ') {
                event.preventDefault();
                fileInput.click();
            }
        });
        dropZone.addEventListener('dragover', (event) => {
            event.preventDefault();
            dropZone.classList.add('dragover');
        });
        dropZone.addEventListener('dragleave', () => dropZone.classList.remove('dragover'));
        dropZone.addEventListener('drop', (event) => {
            event.preventDefault();
            dropZone.classList.remove('dragover');
            if (event.dataTransfer.files && event.dataTransfer.files.length) {
                handleFileSelection(event.dataTransfer.files[0]);
            }
        });
        fileInput.addEventListener('change', () => {
            if (fileInput.files && fileInput.files.length) {
                handleFileSelection(fileInput.files[0]);
            }
        });

        $('clearFileBtn').addEventListener('click', clearSelectedFile);
        $('parseBtn').addEventListener('click', handleParse);
        $('generateBtn').addEventListener('click', handleGenerate);
        $('retryGenerateBtn').addEventListener('click', handleGenerate);
        $('userPrompt').addEventListener('input', updatePromptCounter);
    }

    function init() {
        if (useMock) {
            const badge = $('modeBadge');
            badge.hidden = false;
            badge.textContent = 'Демо-режим: заглушка';
        }
        bindEvents();
        updatePromptCounter();
        showSection('home-view');
        loadLibrary();
    }

    init();
})();
