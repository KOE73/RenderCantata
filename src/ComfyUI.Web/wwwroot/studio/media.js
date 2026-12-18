const studioMedia = {
    kind(job) { return job.mediaType?.split('/')[0] || 'image'; },
    extension(job) {
        return ({'audio/mpeg':'mp3','video/mp4':'mp4','audio/wav':'wav','audio/flac':'flac','image/jpeg':'jpg','image/png':'png'})[job.mediaType] || 'bin';
    },
    clear(host) {
        const item=host.firstElementChild;
        if(item instanceof HTMLMediaElement) {item.pause();item.removeAttribute('src');item.load();}
        host.replaceChildren();
    },
    show(host,job) {
        const kind=this.kind(job);
        const tag=kind==='video'||kind==='audio'?kind:'img';
        let element=host.firstElementChild;
        if (element?.localName!==tag) {
            this.clear(host);
            element=document.createElement(tag);
            host.replaceChildren(element);
            if(tag==='img')element.alt='Результат';
            else { element.controls=true; element.preload='metadata'; }
        }
        if (element.getAttribute('src')!==job.resultUrl) element.src=job.resultUrl;
        return element;
    },
    hover(area,host) {
        const pop=document.createElement('div');
        pop.className='queue-hover';pop.alt='';pop.popover='manual';host.append(pop);
        let enter,leave,target='',lastX,lastY;
        const open=()=>pop.matches(':popover-open');
        function hide(){
            clearTimeout(enter);clearTimeout(leave);target='';
            if(open())pop.hidePopover();
        }
        function point(node){
            const button=node?.closest('[data-preview-url]') || (open() && node?.closest('tr')?.querySelector('[data-preview-url]'));
            if(!button||!area.contains(button)){
                if(!open()){clearTimeout(enter);target='';}
                return;
            }
            const url=button.dataset.previewUrl;
            if(target===url)return;
            clearTimeout(enter);target=url;
            async function show(){
                if(!area.isConnected||target!==url||document.querySelector('dialog[open]'))return;
                const next=new Image();next.src=url;
                try{await next.decode();}catch{if(target===url)target='';return;}
                if(!area.isConnected||target!==url||document.querySelector('dialog[open]'))return;
                if(!open()){
                    const box=button.getBoundingClientRect(),left=box.left>innerWidth-box.right;
                    const width=(left?box.left:innerWidth-box.right)-18;
                    if(width<130){target='';return;}
                    pop.style.maxWidth=width+'px';
                    pop.style.left=left?'auto':box.right+8+'px';
                    pop.style.right=left?innerWidth-box.left+8+'px':'auto';
                }
                pop.replaceChildren(next);
                if(!open())pop.showPopover();
            }
            if(open())show();else enter=setTimeout(show,500);
        }
        area.addEventListener('pointermove',e=>{
            if(e.pointerType==='touch')return;
            clearTimeout(leave);lastX=e.clientX;lastY=e.clientY;point(e.target);
        });
        area.addEventListener('pointerleave',()=>{
            lastX=lastY=undefined;
            if(!open())hide();else leave=setTimeout(hide,350);
        });
        area.addEventListener('scroll',()=>{
            if(lastX!=null)requestAnimationFrame(()=>{if(lastX!=null)point(document.elementFromPoint(lastX,lastY));});
        });
        area.addEventListener('click',hide);
        host.addEventListener('keydown',e=>{if(e.key==='Escape')hide();});
        return {hide,attach(button,job){
            if(job.resultUrl&&studioMedia.kind(job)==='image')button.dataset.previewUrl=job.resultUrl;
        }};
    },
    history(panel, refresh) {
        const toggle=panel.querySelector('#thumbs'), range=panel.querySelector('#thumb-size');
        const {hide,attach}=this.hover(panel.querySelector('#generation-history'),panel);
        const resize=()=>panel.style.setProperty('--history-size',range.value+'px');
        toggle.checked=localStorage.getItem('history.thumbs')!=='false';
        range.value=localStorage.getItem('history.size')||'64';
        range.disabled=!toggle.checked; resize();
        range.oninput=resize;
        range.onchange=()=>localStorage.setItem('history.size',range.value);
        toggle.onchange=()=>{hide();localStorage.setItem('history.thumbs',toggle.checked);range.disabled=!toggle.checked;refresh();};

        return {hide, attach(button,job) {
            const slot=document.createElement('span');
            slot.className='history-preview';
            if (toggle.checked) button.prepend(slot);
            if (!job.resultUrl || studioMedia.kind(job)!=='image') return;
            if (toggle.checked) {
                const img=new Image();img.alt='';img.loading='lazy';img.src=job.resultUrl;slot.append(img);
            }
            attach(button,job);
        }};
    }
};
