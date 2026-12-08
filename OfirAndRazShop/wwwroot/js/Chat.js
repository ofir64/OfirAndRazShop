// AI Shopping Assistant - browser side.
// Sends the question to OUR server (/Assistant/Ask) as JSON. The server talks to the AI API.
(function () {
    const panel = document.getElementById('chat-panel');
    if (!panel) return;

    const toggle = document.getElementById('chat-toggle');
    const closeBtn = document.getElementById('chat-close');
    const clearBtn = document.getElementById('chat-clear');
    const messages = document.getElementById('chat-messages');
    const form = document.getElementById('chat-form');
    const input = document.getElementById('chat-input');
    const sendBtn = document.getElementById('chat-send');
    const STORAGE_KEY = 'shopChatLog';
    let busy = false;

    // Conversation history (kept while the browser tab is open)
    let log = [];
    try { log = JSON.parse(sessionStorage.getItem(STORAGE_KEY) || '[]'); } catch { log = []; }

    function saveLog() {
        try { sessionStorage.setItem(STORAGE_KEY, JSON.stringify(log.slice(-30))); } catch { }
    }

    function token() {
        const el = form.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : '';
    }

    function formatPrice(value) {
        return '$' + Number(value).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    function shortSpecs(specs) {
        if (!specs) return 'Specifications not available';
        return specs.split(';').map(s => s.trim()).filter(Boolean).slice(0, 3).join(' · ');
    }

    function renderProduct(p) {
        const a = document.createElement('a');
        a.href = p.url;
        a.className = 'chat-product';

        const img = document.createElement('img');
        img.src = p.imageUrl;
        img.alt = '';
        img.onerror = function () { this.onerror = null; this.src = '/images/no-image.svg'; };

        const info = document.createElement('div');
        info.className = 'small';

        const name = document.createElement('div');
        name.className = 'fw-semibold';
        name.textContent = p.name;

        const price = document.createElement('div');
        if (p.onSale) {
            const old = document.createElement('span');
            old.className = 'text-muted text-decoration-line-through me-1';
            old.textContent = formatPrice(p.price);
            const now = document.createElement('span');
            now.className = 'text-danger fw-semibold';
            now.textContent = formatPrice(p.currentPrice);
            price.append(old, now);
        } else {
            price.className = 'fw-semibold';
            price.textContent = formatPrice(p.currentPrice);
        }

        const stock = document.createElement('div');
        stock.className = 'text-success';
        stock.textContent = 'In stock (' + p.stock + ')';

        const specs = document.createElement('div');
        specs.className = 'text-muted';
        specs.textContent = shortSpecs(p.specifications);

        info.append(name, price, stock, specs);
        a.append(img, info);
        return a;
    }

    function addMessage(role, text, products, cssClass, save = true) {
        const wrap = document.createElement('div');
        wrap.className = 'chat-msg ' + (role === 'user' ? 'chat-user' : 'chat-bot') + (cssClass ? ' ' + cssClass : '');

        const bubble = document.createElement('div');
        bubble.className = 'chat-bubble';
        bubble.dir = 'auto';
        bubble.textContent = text; // textContent (not innerHTML) -> safe from injected HTML
        wrap.appendChild(bubble);

        if (products && products.length) {
            const list = document.createElement('div');
            list.className = 'chat-products';
            products.forEach(p => list.appendChild(renderProduct(p)));
            wrap.appendChild(list);
        }

        messages.appendChild(wrap);
        messages.scrollTop = messages.scrollHeight;

        if (save) {
            log.push({ role: role, text: text, products: products || [], cssClass: cssClass || '' });
            saveLog();
        }
        return wrap;
    }

    function showWelcome() {
        addMessage('bot', 'Hi! I can help you find products, compare them, and answer questions about price, stock and specifications.', null, '', false);
    }

    // The input stays open for typing; only sending is blocked while waiting for an answer
    function setBusy(value) {
        busy = value;
        sendBtn.disabled = value;
        sendBtn.textContent = value ? '...' : 'Send';
    }

    async function ask(question) {
        if (busy) return;

        // History = previous successful messages only (not errors)
        const history = log
            .filter(m => !m.cssClass)
            .slice(-6)
            .map(m => ({ role: m.role === 'user' ? 'user' : 'assistant', text: m.text }));

        addMessage('user', question);
        input.value = '';
        setBusy(true);
        const typing = addMessage('bot', 'Thinking...', null, 'chat-typing', false);

        try {
            const response = await fetch('/Assistant/Ask', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': token()
                },
                body: JSON.stringify({ question: question, history: history })
            });

            const data = await response.json().catch(() => null);
            typing.remove();

            if (!response.ok || !data) {
                const msg = (data && data.error) || 'The AI assistant is unavailable right now. You can keep shopping normally.';
                addMessage('bot', msg, null, 'chat-error');
                return;
            }

            addMessage('bot', data.answer, data.products);
            if (data.noMatch) {
                addMessage('bot', 'No suitable products were found.', null, 'chat-error');
            }
        } catch (e) {
            typing.remove();
            addMessage('bot', 'Could not reach the server. Please check your connection.', null, 'chat-error');
        } finally {
            setBusy(false);
            input.focus();
        }
    }

    // ----- Events -----
    toggle.addEventListener('click', () => {
        panel.classList.toggle('d-none');
        if (!panel.classList.contains('d-none')) input.focus();
    });
    closeBtn.addEventListener('click', () => panel.classList.add('d-none'));
    clearBtn.addEventListener('click', () => {
        log = [];
        saveLog();
        messages.innerHTML = '';
        showWelcome();
    });

    form.addEventListener('submit', e => {
        e.preventDefault();
        if (busy) return;
        const q = input.value.trim();
        if (q.length < 2) return;
        ask(q);
    });

    document.querySelectorAll('.chat-suggestion').forEach(btn =>
        btn.addEventListener('click', () => ask(btn.textContent.trim())));

    // Restore previous conversation
    showWelcome();
    log.forEach(m => addMessage(m.role, m.text, m.products, m.cssClass, false));
})();