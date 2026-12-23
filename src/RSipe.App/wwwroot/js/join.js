// The form on the landing page that asks for an invite (docs/features/join-requests.md). Without this script the
// section stays hidden, and the page says to ask the person who runs RSipe.
(() => {
    'use strict';

    // "kinds", "outOf" and "takeOut" write the server's refusal of a link, email address or phone number in the
    // name, the known name or the message.
    const texts = {
        en: {
            name: 'Enter your name.',
            email: 'Enter a valid email address.',
            knows: 'Enter the full name of someone you know on RSipe.',
            note: 'Keep your message to 300 characters or fewer.',
            kinds: { link: 'link', email: 'email address', phone: 'phone number' },
            outOf: { name: 'your name', knows: 'the name of the person you know', note: 'your message' },
            takeOut: (kind, bit, outOf) => `Take the ${kind} "${bit}" out of ${outOf}.`,
            tooMany: 'Your request is not sent: there were too many requests today. Try again tomorrow.',
            failed: 'Your request is not sent. Check your internet connection, or try again later.',
        },
        nl: {
            name: 'Vul je naam in.',
            email: 'Vul een geldig e-mailadres in.',
            knows: 'Vul de volledige naam in van iemand die je kent bij RSipe.',
            note: 'Houd je bericht op maximaal 300 tekens.',
            kinds: { link: 'de link', email: 'het e-mailadres', phone: 'het telefoonnummer' },
            outOf: { name: 'je naam', knows: 'de naam van wie je kent', note: 'je bericht' },
            takeOut: (kind, bit, outOf) => `Haal ${kind} "${bit}" uit ${outOf}.`,
            tooMany: 'Je aanvraag is niet verstuurd: er waren vandaag te veel aanvragen. Probeer het morgen nog eens.',
            failed: 'Je aanvraag is niet verstuurd. Controleer je internetverbinding, of probeer het later nog eens.',
        },
    };

    const root = document.documentElement;
    const text = texts[root.lang] ?? texts.en;
    const byId = id => document.getElementById(id);
    const fields = { name: byId('join-name'), email: byId('join-email'), knows: byId('join-knows'), note: byId('join-note') };
    const failed = byId('join-failed');
    let sending = false;

    root.dataset.join = '';
    // The section was still hidden when the browser looked for #join.
    if (window.location.hash === '#join') {
        byId('join').scrollIntoView();
    }

    // An empty message hides the error.
    function show(error, message) {
        error.querySelector('span').textContent = message;
        error.hidden = !message;
    }

    function mark(name, message) {
        show(byId(`join-${name}-error`), message);
        if (message) {
            fields[name].setAttribute('aria-invalid', 'true');
        } else {
            fields[name].removeAttribute('aria-invalid');
        }
    }

    function refuse(name, message) {
        mark(name, message);
        fields[name].focus();
    }

    function refusalText({ field, kind, bit }) {
        return kind ? text.takeOut(text.kinds[kind], bit, text.outOf[field]) : text[field];
    }

    async function send() {
        const email = fields.email.value.trim();
        const response = await fetch('/api/v1/join-requests', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                name: fields.name.value,
                email,
                knows: fields.knows.value,
                note: fields.note.value,
                language: root.lang,
                website: byId('join-website').value,
            }),
        });
        if (response.status === 202) {
            byId('join-sent-email').textContent = email;
            byId('join-ask').hidden = true;
            byId('join-sent').hidden = false;
            byId('join-sent-title').focus();
            return;
        }
        if (response.status === 400) {
            const refusal = await response.json();
            if (Object.hasOwn(fields, refusal.field)) {
                refuse(refusal.field, refusalText(refusal));
                return;
            }
        }
        show(failed, response.status === 429 ? text.tooMany : text.failed);
    }

    byId('join-form').addEventListener('submit', event => {
        event.preventDefault();
        if (sending) {
            return;
        }
        Object.keys(fields).forEach(name => mark(name, ''));
        show(failed, '');
        if (!fields.name.value.trim()) {
            refuse('name', text.name);
            return;
        }
        if (!fields.email.value.trim() || !fields.email.validity.valid) {
            refuse('email', text.email);
            return;
        }
        if (!fields.knows.value.trim()) {
            refuse('knows', text.knows);
            return;
        }
        sending = true;
        const button = byId('join-send');
        button.setAttribute('aria-disabled', 'true');
        send()
            .catch(error => {
                console.warn('RSipe could not send the request to join.', error);
                show(failed, text.failed);
            })
            .finally(() => {
                sending = false;
                button.removeAttribute('aria-disabled');
            });
    });
})();
