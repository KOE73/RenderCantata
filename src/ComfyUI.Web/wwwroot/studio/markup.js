function openMarkup(image, original, apply) {
    if (!image?.naturalWidth) return;
    const dlg=document.getElementById('markup'), canvas=dlg.querySelector('canvas');
    const list=dlg.querySelector('select'), label=dlg.querySelector('input');
    const regions=structuredClone(original), ctx=canvas.getContext('2d');
    const scale=Math.min(1,1800/Math.max(image.naturalWidth,image.naturalHeight));
    const w=canvas.width=Math.round(image.naturalWidth*scale);
    const h=canvas.height=Math.round(image.naturalHeight*scale);
    let start=null;
    function paint(moving) {
        ctx.clearRect(0,0,w,h);
        ctx.drawImage(image,0,0,w,h);
        ctx.lineWidth=Math.max(2,Math.min(w,h)/320);
        ctx.fillStyle=ctx.strokeStyle='red';
        ctx.font='bold '+(ctx.lineWidth*6)+'px sans-serif';
        [...regions,...(moving?[moving]:[])].forEach((r,i)=>{
            ctx.strokeRect(r.x*w,r.y*h,r.width*w,r.height*h);
            ctx.fillText(String(i+1),r.x*w+ctx.lineWidth,r.y*h+6*ctx.lineWidth);
        });
    }
    function sync() {
        list.replaceChildren(...regions.map((_,i)=>new Option('Область '+(i+1),i)));
        list.selectedIndex=regions.length-1;
        list.disabled=label.disabled=!regions.length;
        list.onchange();
        paint();
    }
    list.onchange=()=>label.value=regions[list.selectedIndex]?.label || '';
    label.oninput=()=>regions[list.selectedIndex].label=label.value;
    const point=e=>{
        const b=canvas.getBoundingClientRect();
        const clamp=n=>Math.max(0,Math.min(1,n));
        return [clamp((e.clientX-b.left)/b.width),clamp((e.clientY-b.top)/b.height)];
    };
    function box(e) {
        const [x,y]=point(e),[a,b]=start;
        return {x:Math.min(x,a),y:Math.min(y,b),width:Math.abs(x-a),height:Math.abs(y-b),label:''};
    }
    canvas.onpointerdown=e=>{
        if (!e.isPrimary || e.button!==0 || regions.length>=12) return;
        canvas.setPointerCapture(e.pointerId);
        start=point(e);
    };
    canvas.onpointermove=e=>{if(start && e.isPrimary)paint(box(e));};
    canvas.onpointercancel=()=>{start=null;paint();};
    canvas.onpointerup=e=>{
        if(!start || !e.isPrimary)return;
        const r=box(e); start=null;
        if(r.width*w>3 && r.height*h>3) regions.push(r);
        sync();
        label.focus();
    };
    dlg.querySelector('#undo-region').onclick=()=>{regions.pop();sync();};
    dlg.querySelector('#clear-regions').onclick=()=>{regions.length=0;sync();};
    dlg.querySelector('#cancel-regions').onclick=()=>dlg.close();
    dlg.querySelector('#apply-regions').onclick=()=>{apply(regions);dlg.close();};
    sync();
    dlg.showModal();
}
