function resultViewer(dialog, name, download, {queue = false} = {}) {
    const get=id=>dialog.querySelector('#'+id);
    const current=get('current-result'), parent=get('parent-result');
    const lock=get('view-lock'),compare=get('view-compare');
    const prev=get('view-prev'),next=get('view-next');
    const strip=get('view-strip'),divider=get('view-divider'),toggle=get('view-list');
    const body=strip.parentElement;
    if(queue){
        dialog.setAttribute('aria-label','Просмотр результатов очереди');
        strip.setAttribute('aria-label','Результаты очереди');
        toggle.dataset.tooltip='Показать или скрыть список результатов';
        compare.closest('label').hidden=true;
    }
    function resizeStrip(value){
        const w=Math.max(76,Math.min(360,Math.round(value)));
        body.style.setProperty('--strip',w+'px');
        divider.setAttribute('aria-valuenow',w);
    }
    divider.setAttribute('aria-valuemin','76');
    divider.setAttribute('aria-valuemax','360');
    resizeStrip(Number(localStorage.getItem('studio.stripWidth'))||146);
    const persistWidth=()=>localStorage.setItem('studio.stripWidth',divider.getAttribute('aria-valuenow'));
    divider.onpointerdown=e=>{
        e.preventDefault();divider.setPointerCapture(e.pointerId);
        divider.onpointermove=event=>resizeStrip(event.clientX-body.getBoundingClientRect().left);
        divider.onlostpointercapture=()=>{divider.onpointermove=null;persistWidth();};
    };
    divider.onkeydown=e=>{
        if(!['ArrowLeft','ArrowRight'].includes(e.key))return;
        e.preventDefault();e.stopPropagation();
        resizeStrip(strip.offsetWidth+(e.key==='ArrowLeft'?-12:12));persistWidth();
    };
    toggle.onclick=()=>{
        strip.hidden=divider.hidden=!strip.hidden;
        toggle.setAttribute('aria-pressed',String(!strip.hidden));
        if(!strip.hidden)strip.children[index]?.scrollIntoView({block:'nearest'});
    };
    function thumbnails(){
        strip.replaceChildren(...list.map((job,i)=>{
            const button=document.createElement('button'),img=new Image(),label=document.createElement('span');
            img.loading='lazy';img.alt='';
            label.textContent='#'+job.number+' · '+name(job);
            button.type='button';
            if(hasImage(job)){img.src=job.resultUrl;button.append(img);}
            else {
                const icon=document.createElement('i');
                icon.className=studioMedia.kind(job)==='video'?'ti ti-video':'ti ti-music';
                button.append(icon);
            }
            button.append(label);
            button.setAttribute('aria-label',label.textContent);
            button.onclick=()=>show(i);
            return button;
        }));
    }
    const panes=[current,parent];
    let list=[],index=0,scale=null,cx=.5,cy=.5,drag;
    lock.checked=localStorage.getItem('studio.keepZoom')!=='false';
    lock.onchange=()=>localStorage.setItem('studio.keepZoom',lock.checked);
    const host=p=>p.querySelector('.media-host');
    const clamp=(x,min,max)=>Math.min(max,Math.max(min,x));
    const hasImage=j=>j?.resultUrl&&studioMedia.kind(j)==='image';
    function layout(){
        if(!dialog.open)return;
        for(const pane of panes){
            if(pane.hidden)continue;
            const box=host(pane),job=pane.job,img=box.firstElementChild;
            if(!hasImage(job)||!img||!job.width||!job.height)continue;
            const fit=Math.min(box.clientWidth/job.width,box.clientHeight/job.height);
            const z=scale??fit,w=job.width*z,h=job.height*z;
            const dx=Math.max(0,(w-box.clientWidth)/2),dy=Math.max(0,(h-box.clientHeight)/2);
            const x=clamp((.5-cx)*w,-dx,dx),y=clamp((.5-cy)*h,-dy,dy);
            pane.view={z,w,h,x,y};
            img.style.width=w+'px';img.style.height=h+'px';
            img.style.transform='translate('+x+'px,'+y+'px)';
            box.classList.toggle('movable',dx>0||dy>0);
            if(pane===current)get('view-scale').textContent=Math.round(z*100)+' %';
        }
    }
    function reset(){scale=null;cx=cy=.5;layout();}
    function zoom(z,pane=current,e){
        const v=pane.view;
        if(!v)return;
        const rect=host(pane).getBoundingClientRect();
        const x=e?e.clientX-rect.left-rect.width/2:0,y=e?e.clientY-rect.top-rect.height/2:0;
        scale=clamp(z,.05,32);
        cx=clamp(.5+(x-v.x)/v.w-x/(pane.job.width*scale),0,1);
        cy=clamp(.5+(y-v.y)/v.h-y/(pane.job.height*scale),0,1);
        layout();
    }
    for(const pane of panes){
        const box=host(pane);
        box.addEventListener('wheel',e=>{
            e.preventDefault();
            if(pane.view)zoom(pane.view.z*(e.deltaY<0?1.2:1/1.2),pane,e);
        },{passive:false});
        box.ondblclick=e=>!pane.view?undefined:scale===null?zoom(Math.max(1,pane.view.z*2),pane,e):reset();
        box.onpointerdown=e=>{
            if(e.button!==0||!box.classList.contains('movable'))return;
            e.preventDefault();box.setPointerCapture(e.pointerId);
            drag={id:e.pointerId,x:e.clientX,y:e.clientY,view:pane.view};
        };
        box.onpointermove=e=>{
            if(drag?.id!==e.pointerId)return;
            const v=drag.view;
            const dx=Math.max(0,(v.w-box.clientWidth)/2),dy=Math.max(0,(v.h-box.clientHeight)/2);
            cx=.5-clamp(v.x+e.clientX-drag.x,-dx,dx)/v.w;
            cy=.5-clamp(v.y+e.clientY-drag.y,-dy,dy)/v.h;
            layout();
        };
        box.onlostpointercapture=()=>drag=null;
    }
    function paint(pane,job){
        pane.hidden=!job;pane.job=job;pane.view=null;
        host(pane).classList.remove('movable');
        if(!job){studioMedia.clear(host(pane));return;}
        const caption=pane.querySelector('figcaption');
        caption.textContent=['#'+job.number,name(job),job.width && job.height ? job.width+' × '+job.height : '',
            queue ? new Date(job.queuedUtc).toLocaleString('ru-RU') : job.prompt].filter(Boolean).join(' · ');
        caption.dataset.tooltip=caption.textContent;
        host(pane).classList.toggle('alpha-preview',['rgba','extract'].includes(job.scenarioId));
        const img=studioMedia.show(host(pane),job);
        img.draggable=false;img.alt='Результат #'+job.number;
    }
    function show(i){
        if(i<0||i>=list.length)return;
        drag=null;
        if(!lock.checked&&index!==i){scale=null;cx=cy=.5;}
        index=i;
        for(const [n,item] of Array.from(strip.children).entries())item.setAttribute('aria-pressed',String(n===i));
        if(!strip.hidden)strip.children[i].scrollIntoView({block:'nearest'});
        const job=list[i],source=list.find(j=>j.id===job.parentId);
        compare.disabled=!source;
        get('view-minus').parentElement.hidden=lock.closest('label').hidden=!hasImage(job);
        paint(parent,compare.checked?source:null);
        paint(current,job);
        prev.disabled=i===0;next.disabled=i===list.length-1;
        get('view-index').textContent=(i+1)+' / '+list.length;
        download(get('save-full'),job);
        layout();
    }
    compare.onchange=()=>show(index);
    prev.onclick=()=>show(index-1);next.onclick=()=>show(index+1);
    get('view-fit').onclick=reset;
    get('view-native').onclick=()=>zoom(1);
    get('view-minus').onclick=()=>current.view&&zoom(current.view.z/1.25);
    get('view-plus').onclick=()=>current.view&&zoom(current.view.z*1.25);
    get('view-close').onclick=()=>dialog.close();
    dialog.onkeydown=e=>{
        if(e.altKey||e.ctrlKey||e.metaKey||e.target instanceof HTMLMediaElement)return;
        if(!hasImage(list[index])&&!['ArrowLeft','ArrowRight'].includes(e.key))return;
        const action=({ArrowLeft:prev,ArrowRight:next,'+':get('view-plus'),'=':get('view-plus'),'-':get('view-minus'),'0':get('view-fit'),'1':get('view-native')})[e.key];
        if(action){e.preventDefault();action.click();}
    };
    const observer=new ResizeObserver(layout);
    dialog.onclose=()=>{observer.disconnect();for(const p of panes)paint(p,null);list=[];strip.replaceChildren();drag=null;};
    return (jobs,job)=>{
        if(!job.resultUrl||(!queue&&!hasImage(job)))return;
        list=(queue?jobs:jobs.slice().reverse()).map((j,i)=>({...j,number:i+1})).filter(j=>queue?j.resultUrl:hasImage(j));
        compare.checked=false;
        thumbnails();
        scale=null;cx=cy=.5;
        dialog.showModal();
        show(list.findIndex(j=>j.id===job.id));
        observer.observe(host(current));
    };
}
