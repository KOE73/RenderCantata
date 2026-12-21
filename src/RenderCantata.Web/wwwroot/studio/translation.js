function studioTranslation(form) {
    const toggle = form.querySelector('#advanced-editor');
    const enabled = form.querySelector('.prompt-fields').hasAttribute('data-provider');
    const key = 'rendercantata.advanced';
    toggle.checked = localStorage.getItem(key) === '1';
    const pairs = ['prompt','negativePrompt','lyrics'].map(name => {
        const source = form.elements[name], panes = source.parentElement, head = panes.previousElementSibling;
        const target = document.createElement('textarea');
        target.maxLength = source.maxLength;
        target.rows = source.rows;
        target.placeholder = 'Перевод на английский';
        target.setAttribute('aria-label',head.textContent + ' · перевод');
        panes.append(target);
        const controls = document.createElement('span');
        controls.className = 'translation-tools';
        controls.innerHTML = '<button type="button">Перевести</button><label><input type="checkbox"> Использовать перевод</label><small role="status"></small>';
        head.append(controls);
        const button = controls.querySelector('button'), use = controls.querySelector('input'), status = controls.querySelector('small');
        button.hidden = !enabled;
        button.dataset.tooltip = 'Отправить только это поле в SPLA. Проверьте надписи и реплики перед запуском.';
        let pending;
        function cancel() {
            pending?.abort();
            pending = null;
            button.disabled = false;
            button.textContent = 'Перевести';
            status.textContent = '';
        }
        function refresh() {
            controls.hidden = target.hidden = !toggle.checked;
            use.disabled = !target.value.trim();
            if (use.disabled) use.checked = false;
            target.classList.toggle('chosen-text', use.checked);
        }
        source.addEventListener('input', () => {
            cancel();
            use.checked = false;
            if (target.value) status.textContent = 'Оригинал изменён';
            refresh();
        });
        target.oninput = () => { cancel(); refresh(); };
        use.onchange = refresh;
        button.onclick = async () => {
            if (!source.value.trim()) { source.focus(); return; }
            const request = pending = new AbortController();
            button.disabled = true;
            button.textContent = 'Перевожу…';
            status.textContent = '';
            try {
                const response = await fetch('/api/translate', {
                    method:'POST', headers:{'Content-Type':'application/json','X-Comfy-Request':'1'},
                    body:JSON.stringify(source.value), signal:request.signal
                });
                if (!response.ok) throw Error();
                const value = await response.json();
                if (pending !== request) return;
                if (value.length > target.maxLength) {status.textContent='Перевод слишком длинный';return;}
                target.value = value;
                use.checked = false;
                refresh();
            } catch {
                if (!request.signal.aborted) status.textContent='Перевод недоступен';
            } finally {
                if (pending === request) {pending=null;button.disabled=false;button.textContent='Перевести';}
            }
        };
        refresh();
        return {name,source,target,use,refresh,cancel};
    });
    toggle.onchange = () => {
        localStorage.setItem(key,toggle.checked?'1':'0');
        for (const p of pairs) { p.cancel(); p.refresh(); }
    };
    return {
        restore(editors) {
            toggle.checked = !!Object.keys(editors || {}).length || localStorage.getItem(key)==='1';
            for (const p of pairs) {
                p.cancel();
                const saved = editors?.[p.name];
                if (saved) p.source.value = saved.original;
                p.target.value = saved?.translation || '';
                p.use.checked = !!saved?.useTranslation;
                p.refresh();
            }
        },
        apply(data,settings) {
            settings.editors = {};
            for (const {name,source,target,use} of pairs) {
                if (!toggle.checked || source.disabled) continue;
                settings.editors[name] = {original:source.value,translation:target.value,useTranslation:use.checked};
                if (!use.checked) continue;
                if (name==='lyrics') settings.lyrics=target.value;
                else data.set(name,target.value);
            }
            data.set('settings',JSON.stringify(settings));
            return true;
        }
    };
}
