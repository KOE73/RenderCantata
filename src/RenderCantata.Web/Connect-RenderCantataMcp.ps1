$ErrorActionPreference = 'Stop'
$encoding = [Text.UTF8Encoding]::new($false)
[Console]::InputEncoding = $encoding
[Console]::OutputEncoding = $encoding
$endpoint = '__STUDIO_MCP__'
$handler = [Net.Http.HttpClientHandler]::new()
$handler.UseDefaultCredentials = $true
$handler.UseProxy = $false
$handler.AllowAutoRedirect = $false
$client = [Net.Http.HttpClient]::new($handler)
$client.Timeout = [TimeSpan]::FromSeconds(30)
$protocol = $null
try {
    while ($null -ne ($line = [Console]::ReadLine())) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $message = $line | ConvertFrom-Json -AsHashtable
        $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post, $endpoint)
        $response = $null
        try {
            $request.Headers.Accept.ParseAdd('application/json')
            $request.Headers.Accept.ParseAdd('text/event-stream')
            if ($protocol) { $request.Headers.Add('MCP-Protocol-Version', $protocol) }
            $request.Content = [Net.Http.StringContent]::new($line, $encoding, 'application/json')
            $response = $client.Send($request)
            if (-not $response.IsSuccessStatusCode) { throw "HTTP $([int]$response.StatusCode) from RenderCantata MCP" }
            $body = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            if (-not $body) { continue }
            if ($response.Content.Headers.ContentType.MediaType -eq 'text/event-stream') {
                $body = (($body -split '\r?\n' | Where-Object { $_.StartsWith('data:') } |
                    ForEach-Object { $_.Substring(5).TrimStart() }) -join "`n")
            }
            foreach ($frame in ($body -split '\r?\n' | Where-Object { $_.Trim() })) {
                $reply = $frame | ConvertFrom-Json -AsHashtable
                if ($message.method -eq 'initialize' -and $reply.result.protocolVersion) {
                    $protocol = $reply.result.protocolVersion
                }
                [Console]::WriteLine(($reply | ConvertTo-Json -Depth 80 -Compress))
            }
        } catch {
            if ($message.Contains('id')) {
                [Console]::WriteLine((@{ jsonrpc='2.0'; id=$message.id; error=@{
                    code=-32000; message=$_.Exception.Message
                }} | ConvertTo-Json -Depth 8 -Compress))
            } else {
                [Console]::Error.WriteLine($_.Exception.Message)
            }
        } finally {
            if ($null -ne $response) { $response.Dispose() }
            $request.Dispose()
        }
    }
} finally {
    $client.Dispose()
}
