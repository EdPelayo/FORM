# Shows the panel in a browser with simulated Revit answers and reloads it when a frontend file changes.
# Add ?actualizacion to the address to simulate a newer published version.
# Only for design work: nothing here is included in the add-in. Stop it with Ctrl+C.
param([int]$Port = 8741, [int]$PanelWidth = 720)
$ErrorActionPreference = 'Stop'
$frontend = Join-Path (Split-Path -Parent $PSScriptRoot) 'frontend'

$framePage = @"
<!doctype html><html lang="es"><head><meta charset="utf-8"><title>FORM - Vista previa</title>
<style>body{margin:0;background:#8b918d;display:flex;justify-content:center}iframe{width:${PanelWidth}px;height:100vh;border:0;background:#fff}</style>
</head><body><iframe id="panel" title="Panel de FORM"></iframe><script>document.getElementById("panel").src = "/index.html" + location.search;</script></body></html>
"@

$simulator = @'
<script>
(function () {
  const listeners = [];
  const reply = function (text, delay) {
    setTimeout(function () { listeners.forEach(function (listener) { listener({ data: text }); }); }, delay);
  };
  // From the console: simulateRevit("home") is what Revit sends when the panel is closed.
  window.simulateRevit = function (text) { reply(text, 0); };
  const latest = location.search.includes("actualizacion") ? "0.2.0" : "0.1.0";
  let current = "0.1.0";
  const updateState = function () { return "update-state|" + (latest !== current) + "|" + current + "|" + latest; };
  const typeName = function (p) {
    const mm = function (value) { return Math.round(Number(value) * 1e6) / 1e3; };
    return "COC_MuebleCocina-Puerta" + (p[4] === "true" ? "Izquierda" : "Derecha") + "_" +
      mm(p[3]) + "x" + mm(p[2]) + "x" + mm(p[1]) + "mm";
  };
  window.chrome = window.chrome || {};
  window.chrome.webview = {
    addEventListener: function (name, listener) { listeners.push(listener); },
    postMessage: function (message) {
      const parts = message.split("|");
      if (parts[0] === "ready") return;
      if (parts[0] === "check-update") { reply(updateState(), 300); return; }
      reply("Procesando la solicitud en Revit\u2026", 100);
      if (parts[0] === "configure") reply("Colocaci\u00f3n finalizada con el tipo " + typeName(parts) + ". (Simulado)", 1200);
      if (parts[0] === "update-object") reply("Objeto actualizado al tipo " + typeName(parts) + ". (Simulado)", 1200);
      if (parts[0] === "edit-object") reply("edit|0.8|0.6|0.58|true|false|COC_MuebleCocina-PuertaIzquierda_580x600x800mm", 800);
      if (parts[0] === "update-family") {
        current = latest;
        reply(updateState(), 1200);
        reply("El proyecto tiene la versi\u00f3n publicada " + latest + ". (Simulado)", 1250);
      }
    }
  };
  let version = null;
  setInterval(function () {
    fetch("/version").then(function (r) { return r.text(); }).then(function (current) {
      if (version !== null && current !== version) location.reload();
      version = current;
    }).catch(function () { });
  }, 700);
}());
</script>
'@

$types = @{ '.html' = 'text/html'; '.css' = 'text/css'; '.js' = 'text/javascript'; '.svg' = 'image/svg+xml'; '.png' = 'image/png'; '.jpg' = 'image/jpeg' }
$listener = New-Object Net.HttpListener
$listener.Prefixes.Add("http://localhost:$Port/")
$listener.Prefixes.Add("http://127.0.0.1:$Port/")
$listener.Start()
Write-Host "Preview: http://localhost:$Port/"
try {
    while ($true) {
        $pending = $listener.GetContextAsync()
        while (-not $pending.Wait(300)) { }
        $context = $pending.Result
        $response = $context.Response
        try {
            $path = $context.Request.Url.AbsolutePath
            $response.Headers.Add('Cache-Control', 'no-store')
            $body = $null
            if ($path -eq '/') {
                $response.ContentType = 'text/html; charset=utf-8'
                $body = [Text.Encoding]::UTF8.GetBytes($framePage)
            } elseif ($path -eq '/version') {
                $response.ContentType = 'text/plain'
                $stamp = (Get-ChildItem -LiteralPath $frontend -File | ForEach-Object { $_.Name + $_.LastWriteTimeUtc.Ticks }) -join ','
                $body = [Text.Encoding]::UTF8.GetBytes($stamp)
            } else {
                # Only files directly inside frontend are served.
                $name = [IO.Path]::GetFileName($path)
                $file = Get-ChildItem -LiteralPath $frontend -File | Where-Object { $_.Name -eq $name }
                if ($file) {
                    $type = $types[$file.Extension.ToLowerInvariant()]
                    if (-not $type) { $type = 'application/octet-stream' }
                    if ($type -like 'text/*') { $type += '; charset=utf-8' }
                    $response.ContentType = $type
                    if ($file.Extension -eq '.html') {
                        $html = [IO.File]::ReadAllText($file.FullName).Replace('<script src="app.js">', $simulator + '<script src="app.js">')
                        $body = [Text.Encoding]::UTF8.GetBytes($html)
                    } else {
                        $body = [IO.File]::ReadAllBytes($file.FullName)
                    }
                }
            }
            if ($null -eq $body) { $response.StatusCode = 404 }
            else { $response.OutputStream.Write($body, 0, $body.Length) }
        } catch {
            Write-Warning $_.Exception.Message
        } finally {
            try { $response.Close() } catch { }
        }
    }
} finally {
    $listener.Stop()
}
