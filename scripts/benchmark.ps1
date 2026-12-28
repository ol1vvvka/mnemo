param(
    [uri]$BaseUrl = 'http://127.0.0.1:5080',
    [int[]]$Sizes = @(100, 1000),
    [string]$OutputPath = 'artifacts/mvp-benchmark.json',
    [switch]$KeepDocuments
)

$ErrorActionPreference = 'Stop'
if (!$BaseUrl.IsLoopback) { throw 'Бенчмарк разрешён только на локальном стенде.' }
if ($Sizes.Count -lt 1 -or ($Sizes | Where-Object { $_ -lt 10 -or $_ -gt 10000 })) { throw 'Размеры от 10 до 10000.' }
$handler = [System.Net.Http.HttpClientHandler]::new()
$handler.UseProxy = $false
$client = [System.Net.Http.HttpClient]::new($handler)
$client.BaseAddress = [uri]($BaseUrl.AbsoluteUri.TrimEnd('/') + '/')
$created = [System.Collections.Generic.List[guid]]::new()
$measurements = [System.Collections.Generic.List[object]]::new()
$prefix = 'bench' + [guid]::NewGuid().ToString('N').Substring(0, 8)

function Invoke-Timed([string]$Method, [string]$Path, [System.Net.Http.HttpContent]$Content = $null) {
    $request = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($Method), $Path)
    try {
        $request.Content = $Content
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        try {
            $text = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            $watch.Stop()
            if (!$response.IsSuccessStatusCode) { throw "$Method $Path -> $([int]$response.StatusCode)" }
            $data = if ($text -and $response.Content.Headers.ContentType.MediaType -like '*json*') { $text | ConvertFrom-Json } else { $null }
            return [pscustomobject]@{ Ms = $watch.Elapsed.TotalMilliseconds; Data = $data }
        } finally { $response.Dispose() }
    } finally { $request.Dispose() }
}

function Stats($Numbers) {
    $sorted = @($Numbers | Sort-Object)
    $n = $sorted.Count
    if ($n -eq 0) { return $null }
    return [ordered]@{
        count = $n
        p50Ms = [math]::Round($sorted[[math]::Ceiling($n * 0.50) - 1], 2)
        p95Ms = [math]::Round($sorted[[math]::Ceiling($n * 0.95) - 1], 2)
        maxMs = [math]::Round($sorted[-1], 2)
        sumMs = [math]::Round(($sorted | Measure-Object -Sum).Sum, 2)
    }
}

try {
    foreach ($size in ($Sizes | Sort-Object -Unique)) {
        $times = [System.Collections.Generic.List[double]]::new()
        $stage = $created.Count
        for ($i = $stage; $i -lt $size; $i++) {
            $group = $i % 10
            $term = "$prefix$group"
            $markdown = "---`ntitle: Synthetic note $i`ncategory: $prefix`n---`n# Synthetic note $i`n$term $term Search index and knowledge base. $('Deterministic sample text and SQLite. ' * 5)"
            $form = [System.Net.Http.MultipartFormDataContent]::new()
            $content = [System.Net.Http.ByteArrayContent]::new([System.Text.Encoding]::UTF8.GetBytes($markdown))
            $content.Headers.ContentType = [System.Net.Http.Headers.MediaTypeHeaderValue]::new('text/markdown')
            $form.Add($content, 'file', "note-$i.md")
            $result = Invoke-Timed 'POST' 'api/documents' $form
            $created.Add([guid]$result.Data.id)
            $times.Add($result.Ms)
        }
        $rebuild = Invoke-Timed 'POST' 'api/search/reindex'
        $cold = [System.Collections.Generic.List[double]]::new()
        $warm = [System.Collections.Generic.List[double]]::new()
        for ($g = 0; $g -lt 10; $g++) {
            $url = "api/search?q=$prefix$g&category=$prefix&pageSize=20"
            $a = Invoke-Timed 'GET' $url
            $b = Invoke-Timed 'GET' $url
            if ($a.Data.cacheHit -or !$b.Data.cacheHit -or $a.Data.total -ne $b.Data.total) {
                throw 'Некорректный cache hit/miss.'
            }
            $expected = [int][math]::Floor(($size + 9 - $g) / 10)
            if ($a.Data.total -ne $expected) { throw "Неверное число результатов: $($a.Data.total), ожидалось $expected" }
            $cold.Add($a.Ms)
            $warm.Add($b.Ms)
        }
        $measurement = [pscustomobject]@{
            corpus = $size
            importedThisStage = $size - $stage
            import = Stats $times
            reindexMs = [math]::Round($rebuild.Ms, 2)
            coldSearch = Stats $cold
            warmSearch = Stats $warm
        }
        $measurements.Add($measurement)
        $measurement | ConvertTo-Json -Depth 6 | Write-Output
    }
    $result = [ordered]@{
        measuredAtUtc = [DateTimeOffset]::UtcNow.ToString('O')
        environment = [ordered]@{ os = [Environment]::OSVersion.VersionString; processors = [Environment]::ProcessorCount; framework = [System.Runtime.InteropServices.RuntimeInformation]::FrameworkDescription }
        notes = 'HTTP elapsed time, sequential operations, synthetic documents; 10 distinct cold queries and matching repeat queries at each size.'
        measurements = $measurements
    }
    $parent = Split-Path -Parent $OutputPath
    if ($parent) { New-Item -ItemType Directory -Force -Path $parent | Out-Null }
    $result | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $OutputPath -Encoding utf8
} finally {
    if (!$KeepDocuments) {
        foreach ($id in $created) {
            try { Invoke-Timed 'DELETE' "api/documents/$id" | Out-Null } catch { Write-Warning "Не удалось удалить тестовый документ $id" }
        }
    }
    $client.Dispose()
    $handler.Dispose()
}
