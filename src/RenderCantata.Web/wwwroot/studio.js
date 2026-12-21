(() => {
    const states = { Queued: 'В очереди', Running: 'Генерируется', Completed: 'Готово', Failed: 'Ошибка' };
    const byId = id => document.getElementById(id);
    const dateFormat = new Intl.DateTimeFormat('sv-SE', {
        year: 'numeric', month: '2-digit', day: '2-digit',
        hour: '2-digit', minute: '2-digit', second: '2-digit'
    });
    const dateText = utc => utc ? dateFormat.format(new Date(utc.endsWith('Z') ? utc : utc + 'Z')).replaceAll('-', '.') : '—';
    const seconds = new Intl.NumberFormat('ru-RU', {minimumFractionDigits:1, maximumFractionDigits:1});
    async function request(url, options) {
        const response = await fetch(url, options);
        if (!response.ok) throw new Error(response.status === 403 ? 'Доступ закрыт' : 'Запрос не выполнен');
        return response.status === 204 ? null : response.json();
    }
    function cell(row, text) {
        const td = row.insertCell();
        td.textContent = text ?? '';
        return td;
    }
    function action(parent, icon, title, run) {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'studio-icon';
        button.dataset.tooltip = title;
        button.setAttribute('aria-label', title);
        const glyph = document.createElement('i');
        glyph.className = 'ti ti-' + icon;
        glyph.setAttribute('aria-hidden', 'true');
        button.append(glyph);
        button.addEventListener('click', run);
        parent.append(button);
    }
    function studio(form) {
        const portfolio=form.dataset.portfolio==='true';
        const memoryKey=portfolio?'studio.portfolio':'studio.attempt';
        const status = byId('generation-status');
        byId('inspect-models').onclick = async () => {
            const dialog=byId('diagnostics'), body=dialog.querySelector('tbody');
            body.replaceChildren();
            cell(body.insertRow(),'Проверка…');
            dialog.showModal();
            try {
                const entries=await request('/api/diagnostics');
                body.replaceChildren();
                for (const entry of entries) {
                    const row=body.insertRow();
                    for (const v of [entry.model,entry.scenario,entry.template]) cell(row,v);
                    const result=cell(row,entry.issues.join(' · ') || 'Найдены');
                    if(entry.issues.length) result.className='missing';
                }
            } catch (e) { body.replaceChildren();cell(body.insertRow(),e.message); }
        };
        const fields = form.elements;
        const names = Object.fromEntries([...fields.model.options].map(option => [option.value, option.textContent.trim()]));
        const refs = byId('refs'), picker = byId('ref-picker'), list = byId('ref-list');
        const drop = byId('ref-drop'), add = byId('ref-add'), note = byId('ref-note');
        const viewer = byId('ref-view'), full = viewer.querySelector('img');
        studioHelp(form);
        const params = studioParameters(form);
        const translation = studioTranslation(form);
        const supported = params.supports;
        byId('mark-ref').onclick = () => params.annotate(list.querySelector('img'));
        let items = [], revision = 0;
        function clearRefs() {
            revision++;
            for (const item of items) if (item.file) URL.revokeObjectURL(item.url);
            items = [];
        }
        function message(error = '') {
            note.classList.toggle('invalid', !!error);
            note.textContent = error || (!supported() ? 'Только текст' : items.length ? 'Нажмите для увеличения' : '');
            note.dataset.tooltip = note.textContent;
        }
        function drawRefs() {
            params.ready(items.length);
            message();
            if (items.length && !params.edit()) note.textContent='Не участвуют в генерации';
            refs.classList.toggle('text-only', !supported());
            refs.hidden = !supported() && !items.length;
            const limit=params.current().maxReferences;
            byId('ref-count').textContent = items.length + ' / '+limit;
            if(params.edit()&&!items.length)note.textContent='Добавьте исходник';
            if(params.current().annotation==='layout')note.textContent='Разметьте чистый холст';
            if(params.current().firstImageNode)note.textContent=items.length>limit?'Оставьте одно фото':'Обрезка по центру';
            add.disabled = !supported() || items.length >= limit;
            drop.disabled = !supported();
            drop.querySelector('strong').textContent = supported() ? 'Перетащите изображения или выберите файлы' : 'Модель не принимает референсы';
            drop.hidden = !!items.length;
            list.hidden = !items.length; list.style.setProperty('--columns', items.length);
            list.replaceChildren();
            for (const [index, item] of items.entries()) {
                const tile = document.createElement('div');
                tile.innerHTML = '<button type="button" class="ref-thumb"><img alt=""></button><span></span>';
                const thumb = tile.firstChild, img = thumb.firstChild;
                tile.lastChild.textContent = (index+1)+' · '+item.name;
                if(index>0){
                    action(tile,'arrow-left','Сделать первым референсом',()=>{
                        params.clear();
                        items.unshift(...items.splice(index,1));
                        drawRefs();
                    });
                    tile.lastChild.classList.add('make-first');
                }
                thumb.dataset.tooltip = 'Увеличить ' + item.name;
                thumb.setAttribute('aria-label', thumb.dataset.tooltip);
                img.onerror = () => { if (tile.isConnected) message('Ошибка чтения файла'); };
                img.src = item.url;
                thumb.onclick = () => {
                    byId('ref-caption').textContent = item.name + ' · ' + img.naturalWidth + ' × ' + img.naturalHeight;
                    full.src = item.url;
                    viewer.showModal();
                };
                action(tile, 'trash', 'Убрать ' + item.name, () => {
                    if (item.file) URL.revokeObjectURL(item.url);
                    if (index===0) params.clear();
                    items.splice(index, 1);
                    if (!items.length) params.configure(0);
                    drawRefs();
                    (list.children[Math.min(index, items.length - 1)]?.lastChild || (supported() ? drop : fields.model)).focus();
                });
                list.append(tile);
            }
        }
        viewer.onclose = () => full.removeAttribute('src');
        function append(files) {
            if (!supported()) return;
            let error = '';
            for (const file of files) {
                if (items.length >= params.current().maxReferences) { error = 'Лимит фото — '+params.current().maxReferences; break; }
                if (!['image/jpeg','image/png'].includes(file.type)) { error = 'Только PNG и JPEG'; continue; }
                if (!file.size || file.size > 10485760) { error = 'Нужен файл до 10 МБ'; continue; }
                items.push({file, name:file.name, url:URL.createObjectURL(file)});
            }
            if (items.length && !params.edit() && params.current().annotation!=='layout') params.configure(items.length,params.current().id==='rgba'?'extract':undefined);
            drawRefs();
            message(error);
        }
        add.onclick = drop.onclick = () => picker.click();
        picker.onchange = () => { append(picker.files); picker.value = ''; };
        refs.ondragover = e => {
            e.preventDefault();
            e.dataTransfer.dropEffect = add.disabled ? 'none' : 'copy';
            refs.classList.toggle('dragging', !add.disabled);
        };
        refs.ondragleave = e => { if (!refs.contains(e.relatedTarget)) refs.classList.remove('dragging'); };
        refs.ondrop = e => {
            e.preventDefault();
            refs.classList.remove('dragging');
            append(e.dataTransfer.files);
        };
        function paste(e) {
            if (!form.isConnected || !supported() || document.querySelector('dialog[open]') || !e.clipboardData.files.length) return;
            e.preventDefault();
            append(e.clipboardData.files);
        }
        document.addEventListener('paste', paste);
        const chains = byId('chains'), versions = byId('generation-history');
        const result = byId('show-result'), state = byId('result-state');
        const search = byId('chain-search');
        let jobs = new Map(), groups = new Map(), roots = new Map();
        let initial = true, lastHistory, requestNumber = 0;
        const name = job => names[job.model] ?? job.model;
        const active = () => jobs.get(fields.parentId.value);
        const fixed = byId('fix-seed'), seed = fields.seed, repeat = byId('repeat-seed');
        const submit = form.querySelector('[type=submit]');
        function validateSeed() {
            const valid = /^[0-9]{1,20}$/.test(seed.value) && BigInt(seed.value) <= 18446744073709551615n;
            seed.setCustomValidity(seed.value && !valid ? 'Введите целое число от 0 до 18446744073709551615' : '');
        }
        seed.oninput = () => {
            fixed.checked = !!seed.value;
            validateSeed();
        };
        fixed.onchange = () => {
            seed.value = fixed.checked ? active()?.seed ?? String(Math.floor(Math.random() * 1e10)) : '';
            validateSeed();
            if (fixed.checked) seed.select();
        };
        repeat.onclick = () => {
            const job = active();
            if (!job?.seed || job.mediaRemovedUtc || submit.disabled) return;
            select(job);
            fixed.checked = true;
            seed.value = job.seed;
            form.requestSubmit(submit);
        };
        const modelPicker=byId('model-picker'), openPicker=byId('model-open');
        let posting=false;
        const archived=id=>Array.from(fields.model.options).some(o=>o.value===id&&o.disabled);
        function showModel(){
            const id=fields.model.value;
            openPicker.querySelector('span').textContent=names[id]+(archived(id)?' · отключена, выберите другую':'');
            for(const b of modelPicker.querySelectorAll('[data-model]'))b.setAttribute('aria-pressed',String(b.dataset.model===id));
            submit.disabled=posting||archived(id);
        }
        function filterModels(tag){
            for(const b of modelPicker.querySelectorAll('[data-tag]'))b.setAttribute('aria-pressed',String(b.dataset.tag===tag));
            for(const b of modelPicker.querySelectorAll('[data-model]'))b.hidden=!!tag&&!b.querySelector('small').textContent.split(' · ').includes(tag);
        }
        byId('model-tags').onclick=e=>{if(e.target.dataset.tag!=null)filterModels(e.target.dataset.tag);};
        byId('fix-seed').parentElement.dataset.tooltip='Seed задаёт начальный шум. Зафиксируйте число, чтобы сравнить правки при одинаковых настройках.';
        byId('negative-label').dataset.tooltip='Укажите нежелательные детали, например водяные знаки или лишний текст.';
        openPicker.onclick=()=>{
            filterModels('');
            modelPicker.showModal();
            modelPicker.querySelector('[aria-pressed=true]')?.focus();
        };
        modelPicker.onclick=e=>{
            const button=e.target.closest('[data-model]');
            if(!button)return;
            fields.model.value=button.dataset.model;
            fields.model.dispatchEvent(new Event('change',{bubbles:true}));
            modelPicker.close();
        };
        fields.model.onchange = () => { showModel(); params.configure(items.length); drawRefs(); };
        showModel();
        fields.scenario.onchange = () => { params.display(); drawRefs(); };
        params.restore(null);
        const chosen=new URLSearchParams(location.search).get('mode');
        if(chosen)params.configure(0,chosen);
        drawRefs();
        const chainHover=studioMedia.hover(chains,chains.parentElement);
        const previews = studioMedia.history(versions.closest('.versions'),render);
        function remember(id) {
            const url = new URL(location.href);
            url.hash = id || 'new';
            window.history.replaceState(window.history.state, '', url);
            sessionStorage.setItem(memoryKey, id || 'new');
        }
        function select(job) {
            clearRefs();
            fixed.checked = false;
            seed.value = '';
            validateSeed();
            fields.parentId.value = job?.id || '';
            if (job) fields.model.value = job.model;
            else if(archived(fields.model.value))fields.model.selectedIndex=0;
            showModel();
            fields.prompt.value = job?.prompt || '';
            fields.negativePrompt.value = job?.negativePrompt || '';
            if (job) items = Array.from({length:job.references}, (_, i) => ({
                name:'Референс ' + (i + 1), url:'/api/attempts/' + job.id + '/references/' + i
            }));
            params.restore(job);
            translation.restore(job?.settings?.editors);
            drawRefs();
            remember(job?.id);
            status.textContent = '';
            render();
        }
        byId('new-chain').onclick = () => {
            initial = false;
            search.value = '';
            select(null);
            fields.prompt.focus();
        };
        function download(link, job) {
            link.href = job.resultUrl;
            link.download = job.fileName;
        }
        const openResult=resultViewer(byId('result-dialog'),name,download);
        result.onclick=()=>{
            const job=active();
            if(job && studioMedia.kind(job)==='image')openResult(groups.get(roots.get(job.id))||[],job);
        };
        function editChain(root,attempts,deleting){
            const dialog=byId('chain-action'),editor=dialog.querySelector('form');
            const input=editor.querySelector('input'),[cancel,apply]=editor.querySelectorAll('button');
            const error=editor.querySelector('output'),prompt=attempts.at(-1).prompt;
            const title=attempts[0].chainTitle||prompt;
            byId('chain-heading').textContent=deleting?'Удалить всю цепочку?':'Переименовать цепочку';
            input.hidden=input.disabled=deleting;
            input.value=title.slice(0,160);
            editor.querySelector('p').textContent=deleting?'«'+title.slice(0,100)+'» · Попыток: '+attempts.length+
                '. Все ветки, промпты, результаты и референсы этой цепочки будут удалены с сайта без возможности отмены. Копии движка сохранятся.':'';
            error.textContent='';
            apply.textContent=deleting?'Удалить всю цепочку':'Сохранить';
            apply.classList.toggle('danger',deleting);
            cancel.onclick=()=>dialog.close();
            dialog.oncancel=e=>{if(apply.disabled)e.preventDefault();};
            editor.onsubmit=async e=>{
                e.preventDefault();
                if(apply.disabled)return;
                if(!deleting&&!input.value.trim()){error.textContent='Введите название';return;}
                cancel.disabled=apply.disabled=true;
                try{
                    const r=await fetch('/api/chains/'+root+(deleting?'/delete':'/rename'),{
                        method:'POST',headers:{'Content-Type':'application/json','X-Comfy-Request':'1'},
                        body:JSON.stringify(deleting?attempts.map(a=>a.id):input.value.trim())});
                    const clear=deleting&&active()?.chainId===root;
                    lastHistory=null;await refresh(true);
                    if(!r.ok){error.textContent=r.status===409?'Состав цепочки изменился или попытка защищена. Откройте цепочку заново.':'Операция не завершена. Проверьте историю.';return;}
                    if(clear)select(null);
                    dialog.close();
                }catch{error.textContent='Проверьте соединение и обновите историю.';}
                finally{cancel.disabled=apply.disabled=false;}
            };
            dialog.showModal();
            if(deleting)cancel.focus();else input.select();
        }
        function drawChains() {
            const query = search.value.trim().toLowerCase();
            const fragment = document.createDocumentFragment();
            for (const [root, attempts] of groups) {
                const match = attempts.find(j => !query || [j.chainTitle,name(j), j.prompt, j.negativePrompt, j.settings?.editors?.prompt?.original].join(' ').toLowerCase().includes(query));
                if (!match) continue;
                const button = document.createElement('button');
                button.type = 'button';
                button.innerHTML = '<span></span><small></small>';
                const preview = attempts.find(j => j.resultUrl && studioMedia.kind(j)==='image');
                if (preview) {
                    chainHover.attach(button,preview);
                    const img = new Image();
                    img.alt = '';
                    img.loading = 'lazy';
                    img.src = preview.resultUrl;
                    button.prepend(img);
                }
                button.querySelector("span").textContent = match.chainTitle || (query ? match.prompt : attempts.at(-1).prompt);
                button.lastChild.textContent = attempts.length;
                button.dataset.tooltip = name(match) + ' · ' + dateText(match.createdUtc) + '\n' + button.querySelector("span").textContent;
                button.setAttribute('aria-pressed', String(roots.get(fields.parentId.value) === root));
                button.onclick = () => { select(match); versions.scrollTop = 0; };
                const row=document.createElement('div');
                row.className='chain-row';row.append(button);
                action(row,'pencil','Переименовать цепочку',()=>editChain(root,attempts,false));
                if(attempts.every(a=>a.canDelete))
                    action(row,'trash','Удалить всю цепочку',()=>editChain(root,attempts,true));
                fragment.append(row);
            }
            chains.replaceChildren(fragment);
            if (!chains.children.length) chains.textContent = query ? 'Ничего не найдено' : 'Пока нет генераций';
        }
        const removal=byId('delete-attempt'), confirmDelete=byId('delete-confirm');
        function askDelete(job,number){
            byId('delete-summary').textContent='#'+number+' · '+name(job)+' · '+dateText(job.createdUtc);
            const error=removal.querySelector('output');
            error.textContent='';
            confirmDelete.onclick=async()=>{
                if(confirmDelete.disabled)return;
                confirmDelete.disabled=true;
                removal.querySelector('button').disabled=true;
                try{
                    const response=await fetch('/api/attempts/'+job.id,{method:'DELETE',headers:{'X-Comfy-Request':'1'}});
                    if(!response.ok&&response.status!==404){
                        error.textContent=response.status===409?'Эта попытка защищена.':'Удаление не завершено. Повторите попытку.';
                        return;
                    }
                    const siblings=groups.get(job.chainId)||[];
                    const pos=siblings.findIndex(j=>j.id===job.id);
                    const next=siblings[pos+1]||siblings[pos-1];
                    jobs.delete(job.id);lastHistory=null;
                    await refresh(true);
                    if(fields.parentId.value===job.id)select(jobs.get(next?.id)||null);
                    removal.close();
                }catch{error.textContent='Не удалось обновить историю. Проверьте соединение и повторите.';}
                finally{confirmDelete.disabled=false;removal.querySelector('button').disabled=false;}
            };
            removal.oncancel=e=>{if(confirmDelete.disabled)e.preventDefault();};
            removal.showModal();
        }
        search.oninput = drawChains;
        function render() {

            drawChains();
            const job = active();
            byId('selected-size').textContent = job?.ratio ? job.width+'×'+job.height+' · '+job.ratio : '';
            byId('history-seed').textContent = job ? 'Seed ' + (job.seed ?? '—') : '';
            repeat.disabled = archived(job?.model) || !job?.seed || job.mediaRemovedUtc || submit.disabled;
            const save = byId('save-result');
            result.hidden = save.hidden = !job?.resultUrl;
            state.hidden = !result.hidden;
            result.classList.toggle('alpha-preview',['rgba','extract'].includes(job?.scenarioId));
            if (job?.resultUrl) {
                download(save, job);
                save.textContent = 'Скачать ' + studioMedia.extension(job).toUpperCase();
                const element=studioMedia.show(result,job);
                if (element.localName==='img') {
                    element.tabIndex=0;
                    element.setAttribute('role','button');
                    element.alt='Открыть просмотр цепочки';
                    element.onkeydown=e=>{ if(e.key==='Enter'||e.key===' '){e.preventDefault();result.click();} };
                }
            } else {
                studioMedia.clear(result);
                state.textContent = job?.mediaRemovedUtc ? 'Медиа удалены администратором' : job ? job.failure || states[job.status] : 'Выберите цепочку или запустите генерацию';
            }
            const attempts = groups.get(roots.get(job?.id)) || [];
            const fragment = document.createDocumentFragment();
            const number = new Map(attempts.map((j,i) => [j.id, attempts.length - i]));
            for (const j of attempts) {
                const row = document.createElement('div');
                row.innerHTML = '<button type="button"><b></b><span></span><span></span><span></span><span></span></button>';
                const button = row.firstChild;
                const [id, model, time, prompt, statusCell] = button.children;
                id.textContent = '#' + number.get(j.id);
                model.textContent = name(j);
                const source=[...fields.model.options].find(o=>o.value===j.model);
                const scenario=source && JSON.parse(source.dataset.scenarios).find(s=>s.id===j.scenarioId);
                if(scenario)model.dataset.tooltip=name(j)+' · '+scenario.name;
                time.textContent = dateText(j.createdUtc);
                prompt.textContent = j.prompt;
                statusCell.textContent = j.mediaRemovedUtc ? 'Очищено' : states[j.status];
                button.dataset.tooltip = 'Seed ' + (j.seed ?? '—') + '\n' + (j.parentId ? 'Из попытки #' + number.get(j.parentId) + '\n' : '') + j.prompt +
                    (j.negativePrompt ? '\nИсключить · ' + j.negativePrompt : '');
                button.setAttribute('aria-pressed', String(job.id === j.id));
                button.onclick = () => select(j);
                time.textContent = time.textContent.slice(-8);
                time.dataset.tooltip = dateText(j.createdUtc);
                const geometry = document.createElement('span');
                geometry.className = 'history-size';
                geometry.textContent = j.ratio ? j.width+'×'+j.height+' · '+j.ratio : '—';
                prompt.before(geometry);
                previews.attach(button,j);
                if (j.resultUrl) {
                    const link = document.createElement('a');
                    link.innerHTML = '<i class="ti ti-download" aria-hidden="true"></i>';
                    link.dataset.tooltip = 'Скачать '+studioMedia.extension(j).toUpperCase()+' #' + number.get(j.id);
                    link.setAttribute('aria-label', link.dataset.tooltip);
                    download(link, j);
                    row.append(link);
                }
                if(j.canDelete){
                    action(row,'trash','Удалить попытку #'+number.get(j.id),()=>askDelete(j,number.get(j.id)));
                    row.lastChild.classList.add('delete-attempt');
                }
                if(j.canPublish && j.resultUrl){
                    const title=j.published?'Снять с публикации':'Опубликовать в портфолио';
                    action(row,j.published?'eye-off':'upload',title,async()=>{
                        try {
                            await request('/api/portfolio/'+j.id+'?visible='+!j.published,{method:'PUT',headers:{'X-Comfy-Request':'1'}});
                            await refresh(true);
                        }catch(error){status.textContent=error.message;}
                    });
                    row.lastChild.classList.add('publish-attempt');
                    row.lastChild.setAttribute('aria-pressed',String(j.published));
                }
                fragment.append(row);
            }
            versions.replaceChildren(fragment);
        }
        async function refresh(force=false) {
            const serial = ++requestNumber;
            const full=initial||force;
            const data = await request('/api/attempts?portfolio='+portfolio+'&full='+full);
            if (!form.isConnected || serial !== requestNumber) return;
            const snapshot = JSON.stringify(data);
            if (lastHistory === snapshot) return;
            lastHistory = snapshot;
            const recent = new Map(data.map(j => [j.id,j]));
            if(!full)for (const [id, job] of jobs) if (!recent.has(id)) recent.set(id, job);
            jobs = recent;
            groups = new Map();
            roots = new Map();
            for (const job of [...jobs.values()].reverse())
                roots.set(job.id, job.chainId);
            for (const job of jobs.values()) {
                const root = roots.get(job.id);
                if (!groups.has(root)) groups.set(root, []);
                groups.get(root).push(job);
            }
            if (initial) {
                initial = false;
                const modelLink = new URLSearchParams(location.search).has('model');
                const saved = location.hash.slice(1) || (modelLink ? 'new' : sessionStorage.getItem(memoryKey));
                const job = saved === 'new' ? null : jobs.get(saved) || data[0];
                if (job && (saved === job.id || (!fields.prompt.value && !items.length))) {
                    select(job);
                    chains.querySelector('[aria-pressed=true]')?.scrollIntoView({block:'nearest'});
                    versions.querySelector('[aria-pressed=true]')?.scrollIntoView({block:'nearest'});
                    return;
                }
            }
            render();
        }
        form.onsubmit = async event => {
            event.preventDefault();
            if(params.current().minReferences===2 && items.length!==2){
                message('Для композиции нужны два фото');return;
            }
            if(params.edit()&&(!items.length||items.length>params.current().maxReferences)){
                message(items.length?'Оставьте одно фото':'Сначала добавьте фото');add.focus();return;
            }
            const areas=JSON.parse(params.serialize()).regions;
            if(params.current().annotation==='layout'&&(!areas.length||areas.some(r=>!r.label.trim()))){
                message('Добавьте и подпишите рамки макета');return;
            }
            if(params.current().annotation==='move'&&areas.length!==2){
                message('Нужны две рамки — исходное и новое положение');return;
            }
            if(params.current().annotation==='mask'&&!areas.length){
                message('Разметьте область правки на фото');return;
            }
            const data = new FormData(form);
            const selected = params.edit() ? [...items] : [];
            data.set('portfolio',String(portfolio));
            if (!translation.apply(data, JSON.parse(params.serialize()))) return;
            const submitted = revision;
            data.set('reuseReferences', 'false');
            if (submit.disabled) return;
            if (!fixed.checked) data.delete('seed');
            posting = submit.disabled = repeat.disabled = true;
            try {
                for (const item of selected) {
                    let file = item.file;
                    if (!file) {
                        const response = await fetch(item.url);
                        if (!response.ok) throw new Error('Референс недоступен');
                        file = await response.blob();
                    }
                    data.append('references', file, item.name);
                }
                const job = await request('/api/attempts', {method:'POST', headers:{'X-Comfy-Request':'1'}, body:data});
                if (submitted !== revision || !form.isConnected) return;
                fields.parentId.value = job.id;
                remember(job.id);
                search.value = '';
                status.textContent = '';
                await refresh();
                versions.scrollTop = chains.scrollTop = 0;
            } catch (error) { status.textContent = error.message; }
            finally { posting=false; submit.disabled = archived(fields.model.value); repeat.disabled = archived(active()?.model) || !active()?.seed || !!active()?.mediaRemovedUtc; }
        };
        async function tick() {
            if (!form.isConnected) { clearRefs(); document.removeEventListener('paste', paste); return; }
            try { if(!confirmDelete.disabled)await refresh(); } catch (error) { status.textContent = error.message; }
            setTimeout(tick, 4000);
        }
        tick();
    }
    function queue(panel) {
        const rows = byId('queue-rows');
        const status = byId('queue-status');
        const heading = panel.querySelector('h1');
        const controls = document.createElement('div');
        controls.className = 'queue-tools';
        heading.before(controls);
        controls.append(heading);
        controls.insertAdjacentHTML('beforeend', `
            <label><input type="checkbox"> Предпросмотр</label>
            <input type="range" min="40" max="240" step="8" aria-label="Размер миниатюр в пикселях">
            <output></output>`);
        const [enabled, size] = controls.querySelectorAll('input');
        enabled.checked = localStorage.getItem('queue.preview') === 'true';
        size.value = localStorage.getItem('queue.size') || '80';
        const hover=studioMedia.hover(panel.querySelector('.queue-table'),panel);
        const viewer = document.createElement('dialog');
        viewer.className = 'queue-viewer';
        viewer.setAttribute('aria-label', 'Просмотр результатов');
        viewer.innerHTML = `
            <section class="queue-media"></section>
            <div aria-live="polite"></div>
            <button type="button" aria-label="Предыдущее изображение" data-tooltip="Предыдущее изображение (←)">‹</button>
            <button type="button" aria-label="Следующее изображение" data-tooltip="Следующее изображение (→)">›</button>
            <button type="button" aria-label="Закрыть" data-tooltip="Вернуться к очереди (Esc)" autofocus>×</button>`;
        panel.append(viewer);
        const save = document.createElement('a');
        save.className = 'queue-save';
        save.textContent = 'Скачать PNG';
        viewer.append(save);
        const [prev, nextImage, close] = viewer.querySelectorAll('button');
        const picture = viewer.querySelector('.queue-media');
        const caption = viewer.querySelector('div');
        let gallery = [], current = 0;
        function show(index) {
            hover.hide();
            current = (index + gallery.length) % gallery.length;
            const job = gallery[current];
            studioMedia.show(picture,job);
            save.textContent='Скачать '+studioMedia.extension(job).toUpperCase();
            save.href = job.resultUrl;
            save.download = job.fileName;
            caption.textContent = (current + 1) + ' / ' + gallery.length + ' · ' + job.model + ' · ' + dateText(job.queuedUtc);
            prev.disabled = nextImage.disabled = gallery.length < 2;
            if (!viewer.open) viewer.showModal();
        }
        close.onclick = () => viewer.close();
        prev.onclick = () => show(current - 1);
        nextImage.onclick = () => show(current + 1);
        viewer.onkeydown = e => {
            if (e.key === 'ArrowLeft' || e.key === 'ArrowRight') {
                e.preventDefault();
                show(current + (e.key === 'ArrowLeft' ? -1 : 1));
            }
        };
        viewer.onclose = () => studioMedia.clear(picture);

        function updateSize() {
            panel.style.setProperty('--thumb', size.value + 'px');
            controls.querySelector('output').textContent = size.value + ' пкс';
            size.disabled = !enabled.checked;
            panel.classList.toggle('has-thumbs', enabled.checked);
        }
        size.oninput = updateSize;
        size.onchange = () => localStorage.setItem('queue.size', size.value);
        enabled.onchange = () => {
            updateSize();
            for (const button of rows.querySelectorAll('.queue-result')) renderButton(button);
            localStorage.setItem('queue.preview', enabled.checked);
        };
        function renderButton(button) {
            button.textContent = '';
            if (button.dataset.kind!=='image') { button.textContent='Воспроизвести'; return; }
            if (enabled.checked) {
                const img = new Image();
                img.loading = 'lazy';
                img.alt = 'Открыть PNG';
                img.src = button.dataset.url;
                button.append(img);
            } else button.textContent = 'Открыть PNG';
        }
        updateSize();
        let snapshot;
        async function tick() {
            if (!panel.isConnected) return;
            try {
                const log = await request('/api/queue');
                const next = JSON.stringify(log);
                if (snapshot !== next && panel.isConnected) {
                    snapshot = next;

                    rows.replaceChildren();
                    const results = log.filter(job => job.resultUrl);
                    for (const job of log) {
                        const row = rows.insertRow();
                        cell(row, job.model).dataset.tooltip = job.model;
                        cell(row, states[job.status] ?? job.status).dataset.tooltip = job.failure ?? '';
                        cell(row, dateText(job.queuedUtc));
                        cell(row, dateText(job.startedUtc));
                        cell(row, dateText(job.finishedUtc));
                        for (const value of [job.waitSeconds, job.renderSeconds])
                            cell(row, value === null ? '—' : seconds.format(value)).className = 'queue-number';
                        cell(row,job.width ? job.width+'×'+job.height : '—');
                        cell(row,job.ratio || '—');
                        const result = cell(row);
                        if (job.resultUrl) {
                            const button = document.createElement('button');
                            button.type = 'button';
                            button.className = 'queue-result';
                            button.dataset.kind=studioMedia.kind(job);
                            button.dataset.url = job.resultUrl;
                            button.setAttribute('aria-label', 'Открыть результат · ' + job.model + ' · ' + dateText(job.queuedUtc));
                            hover.attach(button,job);

                            button.onclick = () => {
                                gallery = results;
                                show(results.indexOf(job));
                            };
                            renderButton(button);
                            result.append(button);
                        }
                    }
                }
                status.textContent = log.length ? '' : 'Очередь и журнал пусты';
            } catch (error) { status.textContent = error.message; }
            if (panel.isConnected) setTimeout(tick, 4000);
        }
        tick();
    }
    function users(root) {
        const form = byId('user-form');
        const dlg = byId('user-dialog');
        const search = byId('user-search');
        const status = byId('users-status');
        let accounts = [];
        function draw() {
            const list = byId('users-list');
            list.replaceChildren();
            for (const user of accounts) {
                if (!(user.login + ' ' + user.displayName).toLowerCase().includes(search.value.toLowerCase())) continue;
                const row = list.insertRow();
                cell(row, user.login);
                cell(row, user.displayName);
                cell(row, user.administrator ? 'Администратор' : 'Пользователь');
                cell(row, user.active ? 'Разрешён' : 'Заблокирован');
                action(cell(row), 'pencil', 'Изменить пользователя', () => {
                    form.elements.id.value = user.id;
                    form.elements.displayName.value = user.displayName;
                    form.elements.administrator.checked = user.administrator;
                    form.elements.active.checked = user.active;
                    dlg.showModal();
                });
            }
        }
        async function refresh() { accounts = await request('/api/users'); draw(); }
        search.oninput = draw;
        byId('user-close').onclick = () => dlg.close();
        form.onsubmit = async event => {
            event.preventDefault();
            const f = form.elements;
            try {
                await request('/api/users/' + f.id.value, {method:'PUT', headers:{'Content-Type':'application/json','X-Comfy-Request':'1'},
                    body:JSON.stringify({displayName:f.displayName.value, administrator:f.administrator.checked, active:f.active.checked})});
                dlg.close();
                await refresh();
            } catch (error) { status.textContent = error.message; }
        };
        refresh().catch(error => { if (root.isConnected) status.textContent = error.message; });
    }
    function mount() {
        const storage = document.querySelector('[data-media-storage]');
        if (storage && !storage.dataset.bound) { storage.dataset.bound='1'; mountStorage(storage); }
        const form = byId('generation-form');
        if (form && !form.dataset.bound) { form.dataset.bound = '1'; studio(form); }
        const panel = document.querySelector('[data-users]');
        if (panel && !panel.dataset.bound) { panel.dataset.bound = '1'; users(panel); }
        const queuePanel = document.querySelector('[data-queue]');
        if (queuePanel && !queuePanel.dataset.bound) { queuePanel.dataset.bound = '1'; queue(queuePanel); }
    }
    new MutationObserver(mount).observe(document.body, { childList:true, subtree:true });
    mount();
})();
