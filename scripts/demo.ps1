param(
    [uri]$BaseUrl = 'http://127.0.0.1:5080',
    [switch]$KeepDocuments
)

$ErrorActionPreference = 'Stop'
if (!$BaseUrl.IsLoopback) { throw 'Демонстрация разрешена только на локальном стенде.' }

$handler = [System.Net.Http.HttpClientHandler]::new()
$handler.UseProxy = $false
$client = [System.Net.Http.HttpClient]::new($handler)
$client.BaseAddress = [uri]($BaseUrl.AbsoluteUri.TrimEnd('/') + '/')
$created = [System.Collections.Generic.List[guid]]::new()
$category = 'demo-' + [guid]::NewGuid().ToString('N').Substring(0, 8)

function Invoke-Api([string]$Method, [string]$Path, [System.Net.Http.HttpContent]$Content = $null, [int]$Expected = 200) {
    $request = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($Method), $Path)
    try {
        $request.Content = $Content
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        try {
            $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            if ([int]$response.StatusCode -ne $Expected) {
                throw "$Method $Path returned $([int]$response.StatusCode), expected $Expected"
            }
            if ($body -and $response.Content.Headers.ContentType.MediaType -like '*json*') {
                return $body | ConvertFrom-Json
            }
            return $body
        } finally { $response.Dispose() }
    } finally { $request.Dispose() }
}

function Import-Markdown([string]$Markdown, [string]$Name, [int]$Expected = 201) {
    $form = [System.Net.Http.MultipartFormDataContent]::new()
    $content = [System.Net.Http.ByteArrayContent]::new([System.Text.Encoding]::UTF8.GetBytes($Markdown))
    $content.Headers.ContentType = [System.Net.Http.Headers.MediaTypeHeaderValue]::new('text/markdown')
    $form.Add($content, 'file', $Name)
    Invoke-Api 'POST' 'api/documents' $form $Expected
}

function Assert-Demo([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}

try {
    $health = Invoke-Api 'GET' 'health'
    Write-Output "1. API /health: $health"
    $bad = Import-Markdown "---`ntitle: unclosed" 'invalid.md' 400
    Write-Output "2. Некорректный front matter: HTTP 400"
    $focused = Import-Markdown "---`ntitle: Транзакции SQLite`ncategory: $category`ntags: [SQLite, SQL]`n---`n# Транзакции SQLite`nSQLite транзакции. Атомарность транзакций SQLite." 'sqlite.md'
    $created.Add([guid]$focused.id)
    $long = Import-Markdown "---`ntitle: Общий конспект`ncategory: $category`n---`n# Общий конспект`n$('Разработка, сети и алгоритмы. ' * 35)`nТранзакции SQLite." 'general.md'
    $created.Add([guid]$long.id)
    Write-Output "3. Импортировано 2 документа, версия: $($focused.version)"
    $first = Invoke-Api 'GET' "api/documents/$($focused.id)/versions/1"
    Assert-Demo ($first.version -eq 1) 'Версия 1 не найдена'
    $update = @{ markdown = "# Транзакции SQLite`nТранзакции SQLite гарантируют атомарность. SQLite поддерживает транзакции."; expectedVersion = 1; category = $category; tags = @('SQLite', 'SQL') } | ConvertTo-Json
    $v2 = Invoke-Api 'PUT' "api/documents/$($focused.id)" ([System.Net.Http.StringContent]::new($update, [System.Text.Encoding]::UTF8, 'application/json'))
    Assert-Demo ($v2.version -eq 2) 'Не создана версия 2'
    $old = Invoke-Api 'GET' "api/documents/$($focused.id)/versions/1"
    Assert-Demo ($old.markdown -eq $first.markdown -and !$old.isCurrent) 'История изменена'
    Write-Output '4. Версия 2 создана, версия 1 сохранена'
    $query = [uri]::EscapeDataString('транзакции SQLite')
    $url = "api/search?q=$query&category=$category&sort=relevance&pageSize=10"
    $result = Invoke-Api 'GET' $url
    Assert-Demo ($result.total -eq 2 -and $result.items[0].documentId -eq $focused.id -and $result.items[0].version -eq 2) 'Неверное ранжирование/версия'
    Assert-Demo ($result.items[0].matches.Count -gt 0) 'Нет подсветки'
    Write-Output "5. Результаты BM25:"
    $result.items | Select-Object title, version, score | Format-Table -AutoSize | Out-String | Write-Output
    Write-Output "   Фрагмент: $($result.items[0].snippet)"
    $repeat = Invoke-Api 'GET' $url
    Assert-Demo (!$result.cacheHit -and $repeat.cacheHit) 'Ожидался Redis miss, затем hit'
    Write-Output '6. Redis: miss -> hit'
    $update2 = @{ markdown = "# Транзакции SQLite`nSQLite транзакции: новая редакция."; expectedVersion = 2; category = $category; tags = @('SQLite') } | ConvertTo-Json
    $v3 = Invoke-Api 'PUT' "api/documents/$($focused.id)" ([System.Net.Http.StringContent]::new($update2, [System.Text.Encoding]::UTF8, 'application/json'))
    $next = Invoke-Api 'GET' $url
    Assert-Demo (!$next.cacheHit -and $next.revision -gt $repeat.revision -and ($next.items | Where-Object documentId -eq $focused.id).version -eq 3) 'Кэш не инвалидирован'
    Write-Output "7. После обновления cache miss, версия: $($v3.version); ревизия $($repeat.revision) -> $($next.revision)"
    Write-Output 'Демонстрация пройдена.'
} finally {
    if (!$KeepDocuments) {
        foreach ($id in $created) {
            try { Invoke-Api 'DELETE' "api/documents/$id" $null 204 | Out-Null } catch { Write-Warning "Не удалось удалить тестовый документ $id" }
        }
    }
    $client.Dispose()
    $handler.Dispose()
}
