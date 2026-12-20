# Rebuild the offline gallery from the current roster and atlas regions.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dir = Join-Path $root 'tmpbuild/portraitCheck'
New-Item -ItemType Directory -Path $dir -Force | Out-Null
$profiles = @(Get-Content (Join-Path $root 'data/person/officer_portrait_profiles.json') -Raw -Encoding UTF8 | ConvertFrom-Json | Sort-Object charId)
$locations = @{}
Add-Type -AssemblyName System.Drawing
foreach ($file in Get-ChildItem (Join-Path $root 'data/person') -Filter 'person_image_*.json') {
    $key = $file.BaseName.Substring('person_image_'.Length)
    $sheet = [Drawing.Image]::FromFile((Join-Path $root "assets/portrait/team$key.png"))
    try {
        foreach ($region in (Get-Content $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json)) {
            $locations.Add([int]$region.charId, @($region.charId,$key,$region.x,$region.y,$region.width,$sheet.Width,$sheet.Height))
        }
    } finally {
        $sheet.Dispose()
    }
}
$cells = foreach ($p in $profiles) {
    if (!$locations.ContainsKey([int]$p.charId)) { throw "Missing portrait $($p.charId)" }
    ,$locations[[int]$p.charId]
}
$template = @'
<!doctype html><html lang="zh-Hant"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>三國人物圖鑑</title><style>
*{box-sizing:border-box}body{--s:96px;color:#ffe5b8;background:#161310;margin:0;font:16px system-ui}header{background:#211c17;position:sticky;top:0;z-index:1;padding:15px 4vw;border-bottom:1px solid #765736}h1{font:600 24px serif;letter-spacing:.1em;margin:0 0 10px}input,select,button{font:inherit;color:inherit;background:#31271e;border:1px solid #6d533a;border-radius:6px;padding:6px;margin:3px;cursor:pointer}button:hover,button:focus{border-color:#ecc46b}main{display:grid;grid-template-columns:repeat(auto-fill,minmax(calc(var(--s) + 20px),1fr));gap:8px;margin:18px 4vw}main button{margin:0;padding:6px 0;line-height:1.6}i{display:block;width:var(--s);height:var(--s);margin:auto;background-repeat:no-repeat}small{color:#d5b282}dialog{background:#241d16;color:inherit;border:1px solid #ad854b;border-radius:12px;width:min(400px,90vw);text-align:center}dialog::backdrop{background:#000b}a{color:#e3c688}dialog i{--s:min(224px,75vw)}p{line-height:1.6}</style>
<header><h1>三國人物圖鑑　<small>1 – 450</small></h1>
<select id="batch" aria-label="武將範圍"><option value="first">1–212</option><option value="all">全部</option><option value="later">213–450</option></select> <input id="query" placeholder="姓名、編號或外觀" aria-label="搜尋"><select id="size" aria-label="縮圖大小"><option>64</option><option selected>96</option><option>160</option></select> px
<label><input id="hide" type="checkbox">隱藏姓名</label> <button id="shuffle">隨機排列</button><button id="order">依編號</button> <small id="total"></small></header>
<main></main><dialog><article></article><form method="dialog"><button>返回圖鑑</button></form></dialog>
<script>
const data=__PROFILES__,cells=__CELLS__, $=s=>document.querySelector(s)
let indexes=data.map((_,i)=>i)
function render(){
 const main=$('main');main.replaceChildren();document.body.style.setProperty('--s',$('#size').value+'px')
 for(const i of indexes){
 const group=$('#batch').value
 if((group==='first'&&i>=212)||(group==='later'&&i<212))continue
 const r=data[i],q=$('#query').value.trim()
 if(![r.name,r.signature,String(r.charId)].some(v=>v.includes(q)))continue
 const [id,n,x,y,w,sw,sh]=cells[i]
 const thumb='<i style="background-image:url(../../assets/portrait/team'+n+'.png);background-size:'+sw*100/w+'% '+sh*100/w+'%;background-position:'+x*100/(sw-w)+'% '+y*100/(sh-w)+'%"></i>'
 const b=document.createElement('button')
 b.innerHTML=thumb+($('#hide').checked?'揭曉':r.name+'<br><small>'+id+'</small>')
 b.onclick=()=>{$('article').innerHTML=thumb+'<h2>'+id+'　'+r.name+'</h2><p>'+r.signature+'</p>'+(r.reference?'<p>'+r.reference.note+'</p><p><small>章回供人物背景參考，五官與服飾含美術創作。</small></p><a target="_blank" rel="noopener" href="'+r.reference.url+'">'+r.reference.url.split('wiki/')[1]+'</a>':'<small>外觀為美術創作</small>');$('dialog').showModal()};main.append(b)
 }$('#total').textContent=main.children.length+' 位'
}
$('#shuffle').onclick=()=>{for(let i=indexes.length-1;i;i--){let j=Math.floor(Math.random()*(i+1));[indexes[i],indexes[j]]=[indexes[j],indexes[i]]}render()}
$('#order').onclick=()=>{indexes.sort((a,b)=>a-b);render()}
for(let el of document.querySelectorAll('input,select'))el.oninput=render
render()</script></html>
'@
$page = $template.Replace('__PROFILES__', (ConvertTo-Json -InputObject $profiles -Depth 5 -Compress)).Replace('__CELLS__', (ConvertTo-Json -InputObject $cells -Depth 4 -Compress))
Set-Content (Join-Path $dir 'gallery.html') -Value $page -Encoding UTF8
"Gallery ready with $($profiles.Count) portraits"
