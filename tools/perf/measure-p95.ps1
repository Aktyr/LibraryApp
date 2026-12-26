param(
    [string]$BaseUrl = 'http://localhost:7272',
    [ValidateSet('catalog', 'books', 'users', 'audit', 'profile', 'user-books', 'available-books', 'requests')]
    [string]$Endpoint = 'catalog',
    [int]$Requests = 100,
    [int]$Concurrency = 10,
    [string]$Email = '',
    [string]$Password = '',
    [string]$Token = '',
    [string]$UserId = '',
    # Произвольный путь вместо сценария: для сравнения вариантов pageSize и т.п.
    [string]$Path = ''
)

$ErrorActionPreference = 'Stop'

$paths = @{
    'catalog'    = '/api/search/books?pageNumber=1&pageSize=20'
    'books'      = '/api/books'
    'users'      = '/api/users?pageNumber=1&pageSize=20'
    'audit'      = '/api/audit?pageNumber=1&pageSize=50'
    'profile'    = '/api/users/my-profile'
    'user-books' = "/api/users/$UserId/books"
    'available-books' = "/api/rooms/available-books?userId=$UserId&pageNumber=1&pageSize=10&sortBy=title"
    'requests'   = '/api/borrow-requests?pageNumber=1&pageSize=25&sortBy=created&sortDescending=true'
}

if (($Endpoint -eq 'user-books' -or $Endpoint -eq 'available-books') -and [string]::IsNullOrWhiteSpace($UserId)) {
    throw "Pass -UserId for the $Endpoint scenario"
}

if ([string]::IsNullOrWhiteSpace($Token) -and -not [string]::IsNullOrWhiteSpace($Email)) {
    $loginBody = @{ email = $Email; password = $Password } | ConvertTo-Json
    $login = Invoke-RestMethod -Uri "$($BaseUrl.TrimEnd('/'))/api/auth/login" `
        -Method Post -Body $loginBody -ContentType 'application/json'
    if ($login.status -ne 'Ok' -or [string]::IsNullOrWhiteSpace($login.token)) {
        throw "Login failed: $($login.message)"
    }
    $Token = $login.token
}

$url = if ([string]::IsNullOrWhiteSpace($Path)) {
    $BaseUrl.TrimEnd('/') + $paths[$Endpoint]
} else {
    $BaseUrl.TrimEnd('/') + $Path
}

Add-Type -ReferencedAssemblies 'System.Net.Http' -TypeDefinition @"
using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

public class PerfSample
{
    public int Status;
    public double Ms;
    public long Bytes;
}

public static class PerfRunner
{
    public static PerfSample[] Run(string url, string token, int requests, int concurrency, int timeoutSec)
    {
        using (var client = new HttpClient())
        {
            client.Timeout = TimeSpan.FromSeconds(timeoutSec);
            var results = new PerfSample[requests];
            int next = -1;

            var tasks = Enumerable.Range(0, concurrency).Select(_ => Task.Run(async () =>
            {
                while (true)
                {
                    int i = Interlocked.Increment(ref next);
                    if (i >= requests) return;

                    var sample = new PerfSample();
                    var sw = Stopwatch.StartNew();
                    try
                    {
                        using (var req = new HttpRequestMessage(HttpMethod.Get, url))
                        {
                            if (!string.IsNullOrEmpty(token))
                                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

                            using (var resp = await client.SendAsync(req))
                            {
                                sample.Status = (int)resp.StatusCode;
                                var bytes = await resp.Content.ReadAsByteArrayAsync();
                                sample.Bytes = bytes.LongLength;
                            }
                        }
                    }
                    catch
                    {
                        sample.Status = -1;
                    }
                    sw.Stop();
                    sample.Ms = sw.Elapsed.TotalMilliseconds;
                    results[i] = sample;
                }
            })).ToArray();

            Task.WaitAll(tasks);
            return results;
        }
    }
}
"@

# Warm-up: JIT, connection pool, EF query cache.
[void][PerfRunner]::Run($url, $Token, 3, 1, 120)

$samples = [PerfRunner]::Run($url, $Token, $Requests, $Concurrency, 120)
$ok = @($samples | Where-Object { $_.Status -ge 200 -and $_.Status -lt 400 })
$err = @($samples | Where-Object { $_.Status -lt 200 -or $_.Status -ge 400 })

function Get-Percentile([double[]]$values, [double]$p) {
    if ($values.Count -eq 0) { return $null }
    $sorted = $values | Sort-Object
    $index = [Math]::Max(0, [Math]::Ceiling($p * $sorted.Count) - 1)
    return [Math]::Round($sorted[$index], 1)
}

$ms = [double[]]@($ok | ForEach-Object { $_.Ms })
$sizes = [long[]]@($ok | ForEach-Object { $_.Bytes })

$result = [pscustomobject]@{
    Endpoint    = $Endpoint
    Url         = $url
    Requests    = $Requests
    Concurrency = $Concurrency
    Ok          = $ok.Count
    Errors      = $err.Count
    P50Ms       = Get-Percentile $ms 0.50
    P95Ms       = Get-Percentile $ms 0.95
    P99Ms       = Get-Percentile $ms 0.99
    MaxMs       = if ($ms.Count) { [Math]::Round(($ms | Measure-Object -Maximum).Maximum, 1) } else { $null }
    AvgKb       = if ($sizes.Count) { [Math]::Round((($sizes | Measure-Object -Average).Average / 1KB), 1) } else { $null }
}

$format = 'endpoint={0} requests={1} concurrency={2} ok={3} errors={4} p50={5:F1}ms p95={6:F1}ms p99={7:F1}ms max={8:F1}ms avg={9:F1}KB'
$line = [string]::Format(
    [Globalization.CultureInfo]::InvariantCulture,
    $format,
    [object[]]@($result.Endpoint, $result.Requests, $result.Concurrency, $result.Ok, $result.Errors,
        $result.P50Ms, $result.P95Ms, $result.P99Ms, $result.MaxMs, $result.AvgKb))

Write-Output $line
$result | ConvertTo-Json
