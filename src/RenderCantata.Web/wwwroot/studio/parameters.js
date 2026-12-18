function studioParameters(form) {
    const f = form.elements;
    const find = id => form.querySelector('#' + id);
    const steps = find('steps'), mark = find('mark-ref');
    const scenarios = () => JSON.parse(f.model.selectedOptions[0].dataset.scenarios);
    let values = {}, regions = [];
    const current = () => scenarios().find(s => s.id === f.scenario.value);
    const key = () => f.model.value + '/' + f.scenario.value;
    steps.oninput = () => { if (steps.validity.valid) values[key()] = steps.valueAsNumber; };
    const width=find('px-width'),height=find('px-height'),aspect=find('aspect');
    const buttons=find('mode-buttons');
    function limits(){
        const unit=current().multiple;
        const [a,b]=aspect.value==='free'?[1,1]:aspect.value.split(':').map(Number);
        const min=Math.ceil(256/(Math.min(a,b)*unit)), max=Math.floor(2048/(Math.max(a,b)*unit));
        for(const [input,n] of [[width,a],[height,b]]){
            input.step=n*unit;
            input.min=min*n*unit;
            input.max=max*n*unit;
            input.dataset.tooltip='В пикселях, от '+input.min+' до '+input.max+'. Шаг '+input.step+' для этих пропорций. Кратность графа '+unit+'.';
        }
    }
    function validate(){
        for(const el of [width,height])el.setCustomValidity('');
        const w=width.valueAsNumber,h=height.valueAsNumber;
        if(Math.max(w,h)>6*Math.min(w,h))width.setCustomValidity('Соотношение сторон не должно превышать 6 к 1.');
        else if(aspect.value!=='free' && w/width.step!==h/height.step)width.setCustomValidity('Укажите обе стороны в выбранной пропорции.');
    }
    function sync(from,to){
        if(aspect.value!=='free'&&from.validity.rangeOverflow===false&&from.valueAsNumber>=Number(from.min))
            to.value=Math.round(from.valueAsNumber/from.step)*to.step;
        validate();
    }
    width.oninput=()=>sync(width,height);
    height.oninput=()=>sync(height,width);
    aspect.onchange=()=>{
        limits();
        if(aspect.value!=='free'){
            const area=width.valueAsNumber*height.valueAsNumber||1024*1024;
            const n=Math.max(width.min/width.step,Math.min(width.max/width.step,Math.round(Math.sqrt(area/(width.step*height.step)))));
            width.value=n*width.step;height.value=n*height.step;
        }
        validate();
    };
    function controls(mode){
        const byRef=mode.geometry==='reference',fixed=mode.geometry==='fixed';
        find('fixed-output').hidden=!fixed;
        find('lyrics-label').hidden=!mode.lyricsField;
        f.lyrics.required=!!mode.lyricsField;
        f.lyrics.disabled=!mode.lyricsField;
        find('fixed-output').textContent=f.model.selectedOptions[0].dataset.media.startsWith('audio')?(mode.id==='sfx'?'FLAC · 10 с':mode.lyricsField?'FLAC · до 30 с':'FLAC · 30 с'):'MP4 · 384 × 640 · 24 кадр/с';
        find('geometry').hidden=byRef||fixed;
        for(const input of [width,height,aspect])input.disabled=byRef||fixed;
        find('source-size').hidden=!byRef;
        find('source-size').textContent=mode.annotation==='mask'?'Размер исходника':mode.id==='snapback'?'Исходник · 256–2048 пикс.':'По первому фото · ≈1 Мп';
        limits();
        if((byRef||fixed)&&(!width.value||!height.value||!width.validity.valid||!height.validity.valid)){
            aspect.value='2:3';limits();width.value=768;height.value=1152;
        }
        validate();
        const hint='Шаги — число уточнений изображения из шума. Для этого режима начните с '+mode.steps+'. Больше шагов обычно дольше и не всегда лучше.';
        find('steps-label').dataset.tooltip=hint;
        for(const button of buttons.children)button.setAttribute('aria-pressed',String(button.value===mode.id));
    }
    function display() {
        const mode = current();
        if (!mode) return;
        steps.value = values[key()] ?? mode.steps;
        controls(mode);
        f.negativePrompt.disabled = !mode.negative;
        find('negative-label').hidden = !mode.negative;
        mark.hidden = !mode.annotation;
    }
    function configure(count, id) {
        const modes = scenarios();
        buttons.replaceChildren(...modes.map(s=>{
            const button=document.createElement('button');
            button.type='button';button.textContent=s.name;button.value=s.id;
            button.dataset.tooltip=s.purpose||s.name;
            button.onclick=()=>{f.scenario.value=s.id;f.scenario.dispatchEvent(new Event('change'));};
            return button;
        }));
        const mode = modes.find(s=>s.id === id) ?? modes.find(s=>!!s.referenceNode === !!count) ?? modes[0];
        f.scenario.value = mode.id;
        display();
    }
    function restore(job) {
        const bag=job?.settings;
        values = {...bag?.steps};f.lyrics.value=bag?.lyrics||'';
        regions = structuredClone(bag?.regions || []);
        width.value=bag?.width??768;height.value=bag?.height??1152;
        aspect.value='free';
        if(!bag?.freeAspect)for(const option of aspect.options){
            const [a,b]=option.value.split(':').map(Number);
            if(width.value*b===height.value*a)aspect.value=option.value;
        }
        f.negativePrompt.value = job?.negativePrompt || bag?.negativeDraft || '';
        configure(job?.references || 0,job?.scenarioId);
    }
    return {configure,restore,display,current,
        supports:()=>scenarios().some(s=>s.referenceNode),
        edit:()=>!!current()?.referenceNode,
        clear:()=>{regions=[];},
        async annotate(img) {
            const kind=current().annotation;
            if(kind==='layout'){
                if(!width.reportValidity()||!height.reportValidity())return;
                const paper=document.createElement('canvas');
                paper.width=width.valueAsNumber;paper.height=height.valueAsNumber;
                const ctx=paper.getContext('2d');ctx.fillStyle='white';ctx.fillRect(0,0,paper.width,paper.height);
                img=new Image();img.src=paper.toDataURL();await img.decode();
            }
            const dlg=find('markup')||document.getElementById('markup');
            dlg.querySelector('strong').textContent=({layout:'Рамки макета · надписи в двойных кавычках',move:'Первая рамка — объект, вторая — новое положение',mask:'Изменить только внутри рамок'})[kind]||'Обведите область';
            dlg.querySelector('input').placeholder=kind==='layout'?'Предмет или "надпись"':'Что изменить в выделенной области';
            openMarkup(img,regions,updated=>{regions=updated;mark.textContent=regions.length?'Рамки ('+regions.length+')':'Разметить';}); },
        ready(count) {
            const missing = !!current()?.referenceNode && !count;

            mark.disabled = missing;
            mark.textContent = regions.length ? 'Рамки ('+regions.length+')' : 'Разметить';
        },
        serialize() {

            values[key()] = steps.valueAsNumber;
            return JSON.stringify({version:1,lyrics:current().lyricsField?f.lyrics.value:'',width:width.valueAsNumber,height:height.valueAsNumber,freeAspect:aspect.value==='free',steps:values,regions:current().annotation?regions:[],
                negativeDraft:f.negativePrompt.value,fixedSeed:find('fix-seed').checked});
        }
    };
}
