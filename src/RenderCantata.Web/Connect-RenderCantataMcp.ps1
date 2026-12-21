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
            if ($message.method -eq 'tools/call' -and $message.params.name -eq 'enqueue_generation') {
                $refs = $message.params.arguments.references
                if ($null -ne $refs) {
                    if ($refs -isnot [array] -or $refs.Count -gt 4) { throw 'Expected an array of up to four images.' }
                    for ($i=0; $i -lt $refs.Count; $i++) {
                        $ref = $refs[$i]
                        if ($ref -notlike 'file:*') { continue }
                        $leaf = $ref.Substring(5)
                        if ($leaf -notmatch '\A[\p{L}\p{N}_-][\p{L}\p{N} _.-]*\.(png|jpe?g)\z' -or $leaf -match '^(CON|PRN|AUX|NUL|COM\d|LPT\d) *\.') {
                            throw 'Use file:photo.jpg without a path.'
                        }
                        $root = Join-Path ([Environment]::GetFolderPath('UserProfile')) 'RenderCantata-References'
                        $path = Join-Path $root $leaf
                        foreach ($item in $root,$path) {
                            if (![IO.Path]::Exists($item) -or ([IO.File]::GetAttributes($item) -band [IO.FileAttributes]::ReparsePoint)) {
                                throw 'Place a regular image in RenderCantata-References under the bridge user profile.'
                            }
                        }
                        $stream = [IO.File]::OpenRead($path)
                        try {
                            if ($stream.Length -lt 8 -or $stream.Length -gt 10MB) { throw 'Image must be at most 10 MiB.' }
                            $bytes = [byte[]]::new($stream.Length)
                            $stream.ReadExactly($bytes,0,$bytes.Length)
                            $magic = [BitConverter]::ToString($bytes,0,8)
                            if ($magic -ne '89-50-4E-47-0D-0A-1A-0A' -and $magic -notlike 'FF-D8-FF-*') { throw 'PNG or JPEG required.' }
                            $refs[$i] = [Convert]::ToBase64String($bytes)
                        } finally { $stream.Dispose() }
                    }
                    $line = $message | ConvertTo-Json -Depth 80 -Compress
                }
            }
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
