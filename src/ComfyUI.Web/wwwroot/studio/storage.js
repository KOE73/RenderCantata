function mountStorage(panel) {
    const get=id=>panel.querySelector('#storage-'+id);
    const status=get('status'), tree=get('users'), dialog=get('confirm'), refresh=get('refresh');
    const units=['Б','КиБ','МиБ','ГиБ','ТиБ'];
    function size(bytes){
        if(bytes==null)return '—';
        const i=Math.min(units.length-1,Math.floor(Math.log(Math.max(1,bytes))/Math.log(1024)));
        return (bytes/1024**i).toLocaleString('ru-RU',{minimumFractionDigits:i?2:0,maximumFractionDigits:i?2:0})+' '+units[i];
    }
    let data, selected, total, busy=false;
    const expanded=new Set(), thumbs=get('thumbs'), slider=get('size'), view=get('view');
    const hover=studioMedia.hover(tree.closest('.storage-tree'),panel);
    const headers=[...panel.querySelectorAll('th')];
    const fields=['query','state','type'];
    const states={Completed:'Готово',Running:'В работе',Queued:'В очереди',Failed:'Ошибка'};
    let key, sort='bytes', direction=-1;
    function save(){
        if(!key)return;
        localStorage.setItem(key,JSON.stringify({sort,direction,open:[...expanded],thumbs:thumbs.checked,size:slider.value,
            widths:headers.map(h=>h.style.width),filters:fields.map(f=>get(f).value)}));
    }
    function restore(){
        key='storage.settings.'+data.viewerId;
        let prefs={};
        try{prefs=JSON.parse(localStorage.getItem(key))||{};}catch{}
        sort=prefs.sort||'bytes';direction=prefs.direction||-1;
        for(const id of prefs.open||[])expanded.add(id);
        thumbs.checked=prefs.thumbs!==false;slider.value=prefs.size||56;
        fields.forEach((f,i)=>get(f).value=prefs.filters?.[i]||'');
        headers.forEach((h,i)=>h.style.width=prefs.widths?.[i]||'');
        resize();
    }
    function resize(){
        slider.disabled=!thumbs.checked;
        panel.style.setProperty('--storage-size',slider.value+'px');
    }
    function compare(a,b){
        const x=a[sort]??0,y=b[sort]??0;
        return direction*(typeof x==='number'?x-y:String(x).localeCompare(String(y),'ru',{numeric:true})) ||
            a.name.localeCompare(b.name,'ru',{numeric:true});
    }
    function change(){if(!data)return;resize();save();draw();}
    for(const h of headers){
        const field=h.dataset.key;
        if(field){
            const b=document.createElement('button');b.textContent=h.textContent;h.replaceChildren(b);
            b.onclick=()=>{direction=sort===field?-direction:field==='name'?1:-1;sort=field;change();};
        }
        const grip=document.createElement('span');grip.className='storage-grip';h.append(grip);
        grip.onpointerdown=e=>{
            e.preventDefault();grip.setPointerCapture(e.pointerId);
            const start=e.clientX,w=h.offsetWidth;
            grip.onpointermove=m=>{h.style.width=Math.max(64,w+m.clientX-start)+'px';};
            grip.onlostpointercapture=()=>{grip.onpointermove=null;save();};
        };
    }
    for(const f of fields)get(f).oninput=change;
    thumbs.onchange=change;slider.oninput=resize;slider.onchange=save;
    get('reset').onclick=()=>{for(const f of fields)get(f).value='';change();};
    view.onclose=()=>studioMedia.clear(get('content'));
    function preview(host,job){
        const media={mediaType:job.mediaType,resultUrl:'/api/storage/'+job.id+'/preview'};
        const button=document.createElement('button');
        button.className='storage-preview';button.dataset.tooltip='Открыть '+job.result;
        if(thumbs.checked && studioMedia.kind(media)==='image'){
            const image=new Image();image.loading='lazy';image.alt='Открыть';button.append(image);
            studioMedia.show(button,media);
        }else button.textContent='Просмотр';
        button.onclick=()=>{get('caption').textContent=job.result;studioMedia.show(get('content'),media);view.showModal();};
        hover.attach(button,media);host.append(button);
    }
    function summary(items){
        return items.reduce((s,x)=>({count:s.count+x.count,bytes:s.bytes+x.bytes,canFree:s.canFree+x.canFree}),{count:0,bytes:0,canFree:0});
    }
    function draw(){
        tree.replaceChildren();
        const q=get('query').value.toLowerCase().trim(),state=get('state').value,type=get('type').value;
        const filtered=!!(q||state||type);
        const users=[];
        for(const u of data.users){
            const rows=[];
            for(const r of u.rows){
                if(state&&state!==r.status || type==='example'&&r.protection!=='Пример')continue;
                const list=[];
                for(const [name,bytes] of Object.entries(r.files)){
                    const result=name===r.result, free=r.removable.includes(name);
                    if(type==='result'&&!result||type==='ref'&&!name.startsWith('reference-')||type==='free'&&!free)continue;
                    if(q&&![u.login,u.folder,r.folder,r.model,name].some(x=>x.toLowerCase().includes(q)))continue;
                    list.push({name,bytes,count:1,canFree:free?bytes:0,width:result?r.width:0,height:result?r.height:0});
                }
                if(list.length)rows.push({...r,name:r.folder,list:list.sort(compare),...summary(list)});
            }
            if(rows.length||!filtered)users.push({...u,name:u.login,rows:rows.sort(compare),...summary(rows)});
        }
        const shown=summary(users);
        if(!busy)status.textContent=users.length+' польз. · '+shown.count+' файлов · '+size(shown.bytes);
        const ids=users.flatMap(u=>[u.id,...u.rows.map(r=>r.id)]);
        const all=ids.every(id=>expanded.has(id));
        get('expand').textContent=all?'Свернуть все':'Раскрыть все';
        get('expand').onclick=()=>{for(const id of ids)all?expanded.delete(id):expanded.add(id);change();};
        for(const h of headers){
            if(h.dataset.key===sort)h.setAttribute('aria-sort',direction===1?'ascending':'descending');
            else h.removeAttribute('aria-sort');
        }
        function row(item,level){
            const {id,name,count,bytes,canFree}=item;
            const tr=tree.insertRow();tr.className='level-'+level;
            for(let i=0;i<9;i++)tr.insertCell();
            const [path,files,amount,share,free,width,height,stateCell,control]=tr.cells;
            const label=document.createElement(id?'button':'span');
            label.textContent=level===1?name+'   ·   '+item.model:name;
            label.dataset.tooltip=level===0?item.folder:label.textContent;
            if(id){
                label.setAttribute('aria-expanded',expanded.has(id));
                const icon=document.createElement('i');
                icon.className='ti ti-folder'+(expanded.has(id)?'-open':'');label.prepend(icon);
                label.onclick=()=>{
                    if(expanded.has(id))expanded.delete(id);else expanded.add(id);
                    const scroller=tree.closest('.storage-tree'), top=scroller.scrollTop;
                    change();scroller.scrollTop=top;
                };
            }
            path.append(label);files.textContent=count;
            amount.textContent=size(bytes);amount.dataset.tooltip=bytes+' Б';
            const meter=document.createElement('meter');
            meter.min=0;meter.max=total||1;meter.value=bytes;
            share.append(meter,(total?100*bytes/total:0).toFixed(1)+' %');
            free.textContent=size(canFree);
            width.textContent=item.width||'';height.textContent=item.height||'';
            stateCell.textContent=item.protection||states[item.status]||'';
            if(level===1&&item.list.some(x=>x.name===item.result))preview(control,item);
            if(level===0&&canFree){
                const button=document.createElement('button');
                button.textContent='Очистить…';button.disabled=busy||filtered;
                if(filtered)button.dataset.tooltip='Для очистки сбросьте фильтры';
                button.onclick=()=>{
                    selected=item;dialog.returnValue='';
                    get('target').textContent=item.login+' · '+item.rows.reduce((n,r)=>n+r.removable.length,0)+' файлов · '+size(canFree);
                    dialog.showModal();
                };
                control.append(button);
            }
        }
        for(const user of users.sort(compare)){
            row(user,0);
            if(!expanded.has(user.id))continue;
            for(const r of user.rows){
                row(r,1);
                if(expanded.has(r.id))for(const file of r.list)row(file,2);
            }
        }
    }
    async function load(message=''){
        busy=true;refresh.disabled=true;
        status.textContent='Подсчёт…';
        try{
            const r=await fetch('/api/storage');
            if(!r.ok)throw Error(r.status===403?'Только для администратора':'Ошибка чтения каталога');
            data=await r.json();if(!key)restore();
            total=data.users.reduce((v,u)=>v+u.bytes,0);
            get('root').textContent=data.root;
            get('total').textContent=size(total);
            get('free').textContent=size(data.users.reduce((v,u)=>v+u.canFree,0));
            get('input').textContent=size(data.input);get('output').textContent=size(data.output);
            status.textContent=message||'Пользователей '+data.users.length;
            busy=false;draw();if(message)status.textContent=message;
        }catch(err){tree.replaceChildren();status.textContent=err.message;}
        finally{busy=false;refresh.disabled=false;}
    }
    dialog.onclose=async()=>{
        if(dialog.returnValue!=='delete'||!selected||busy)return;
        busy=true;refresh.disabled=true;draw();
        let msg='Ошибка очистки. Проверьте остаток';
        try{
            const response=await fetch('/api/storage/'+selected.id+'?version='+selected.version,
                {method:'DELETE',headers:{'X-Comfy-Request':'1'}});
            if(response.ok)msg='Удалено '+size((await response.json()).removed);
            if(response.status===409)msg='Состав изменился. Проверьте объём ещё раз';
        }finally{selected=null;await load(msg);}
    };
    refresh.onclick=()=>load();
    load();
}
