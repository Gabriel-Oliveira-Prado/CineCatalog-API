# Relatório administrativo local: não abre porta HTTP e não expõe dados no site público.
[CmdletBinding()]
param([string]$OutputPath = (Join-Path ([IO.Path]::GetTempPath()) 'CineCatalog-analise.html'))
$ErrorActionPreference = 'Stop'
$connectionString = if ($env:CINECATALOG_REPORT_CONNECTION) { $env:CINECATALOG_REPORT_CONNECTION } else { 'Server=(localdb)\mssqllocaldb;Database=CineCatalogDb;Integrated Security=true;TrustServerCertificate=true' }
$conn = [System.Data.SqlClient.SqlConnection]::new($connectionString)
try {
    $conn.Open()
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = 'SELECT TOP (15000) Visit,Step,Page,Device,Action,X,Y,Seconds FROM BehaviorSamples WHERE RecordedAt >= DATEADD(day,-7,SYSUTCDATETIME()) ORDER BY RecordedAt DESC, Id DESC'
    $reader = $cmd.ExecuteReader()
    $rows = @(while ($reader.Read()) {
        [ordered]@{v=$reader['Visit'].ToString(); n=$reader['Step']; p=$reader['Page']; d=$reader['Device']; a=$reader['Action']; x=$reader['X']; y=$reader['Y']; t=$reader['Seconds']}
    })
} finally { $conn.Dispose() }
# O JSON vai codificado; nenhum valor do banco é interpolado como HTML executável.
$json = ConvertTo-Json -InputObject $rows -Compress
$data = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($json))
$template = @'
<!doctype html><html lang="pt-BR"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>CineCatalog | Análise local</title>
<style>*{box-sizing:border-box}body{margin:0;padding:clamp(16px,4vw,52px);background:#0c1018;color:#e7e9ef;font:16px/1.5 system-ui}h1,h2{margin-bottom:.35em}p{max-width:72ch;color:#b6bdcb}select,button,input{padding:8px;margin:4px;color:inherit;background:#202b41;border:1px solid #626f87}main{display:flex;gap:40px;flex-wrap:wrap}section{width:min(100%,460px)}.grid{display:grid;grid-template-columns:repeat(10,1fr);gap:2px;background:#111827;padding:6px}.cell{aspect-ratio:1.5;display:grid;place-items:center;font-size:12px}.active{outline:3px solid #ffce72}small{display:block}button{cursor:pointer}</style>
<h1>Análise de navegação</h1><p>Cliques e faixas de rolagem de visitantes que permitiram a análise. Cada visita tem um código temporário. O replay mostra ações, não uma gravação da tela.</p>
<label>Página <select id="page"><option value="home">Início</option><option value="catalog">Catálogo</option></select></label>
<label>Dispositivo <select id="device"><option value="">Todos</option><option value="mobile">Celular</option><option value="desktop">Desktop</option></select></label><p id="count"></p>
<main><section><h2>Mapa de cliques</h2><div id="heat" class="grid"></div><small>Mais intensidade = mais cliques. O topo da grade é o início da página.</small></section>
<section><h2>Sequência de uma visita</h2><label>Visita <select id="visit"></select></label><button id="play">Reproduzir</button><div id="replay" class="grid"></div><label>Etapa <input type="range" min="0" value="0" id="step"></label><p id="event" aria-live="polite"></p></section></main>
<script>
const rows=JSON.parse(atob('__DATA__')),get=id=>document.getElementById(id);let view=[],events=[],timer;
function grid(id,values,index=-1,row=-1){const host=get(id);host.replaceChildren();const peak=Math.max(1,...values);for(let i=0;i<100;i++){const cell=document.createElement('span');cell.className='cell'+(i===index||Math.floor(i/10)===row?' active':'');const v=values[i]||0;cell.style.background='rgba(91,119,244,'+(.09+.85*v/peak)+')';cell.textContent=v||'';host.append(cell);}}
function draw(){const e=events[Number(get('step').value)];grid('replay',[],e?.a==='click'?e.y*10+e.x:-1,e?.a==='scroll'?e.y:-1);get('event').textContent=e?(e.a==='click'?'Clique':'Rolagem')+' · '+e.t+' s · etapa '+e.n:'Nenhuma ação neste filtro.';}
function stop(){clearInterval(timer);timer=null;get('play').textContent='Reproduzir';}
function selectVisit(){stop();events=view.filter(e=>e.v===get('visit').value).sort((a,b)=>a.n-b.n);get('step').max=Math.max(0,events.length-1);get('step').value=0;get('play').disabled=!events.length;draw();}
function refresh(){view=rows.filter(e=>e.p===get('page').value&&(!get('device').value||e.d===get('device').value));const values=Array(100).fill(0);view.filter(e=>e.a==='click').forEach(e=>values[e.y*10+e.x]++);grid('heat',values);const visits=[...new Set(view.map(e=>e.v))];get('visit').replaceChildren(...visits.map((v,i)=>new Option('Visita '+(i+1),v)));get('count').textContent=visits.length+' visita(s), '+view.length+' ação(ões) neste filtro.';selectVisit();}
get('play').onclick=()=>{if(timer){stop();return;}get('step').value=0;draw();get('play').textContent='Pausar';timer=setInterval(()=>{if(+get('step').value>=events.length-1){stop();return;}get('step').value=+get('step').value+1;draw();},750);};get('page').onchange=get('device').onchange=refresh;get('visit').onchange=selectVisit;get('step').oninput=()=>{stop();draw();};refresh();</script></html>
'@
$target = [IO.Path]::GetFullPath($OutputPath)
if ([IO.Path]::GetExtension($target) -ne '.html') { throw 'Escolha um arquivo .html para o relatório.' }
[IO.File]::WriteAllText($target, $template.Replace('__DATA__',$data), [Text.UTF8Encoding]::new($false))
Write-Output $target
