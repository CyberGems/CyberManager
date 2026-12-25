<#
.SYNOPSIS
    Localization guard for CyberManager.

.DESCRIPTION
    Fails when the six shipped languages drift apart. The checks are:

      1. Every language in src/CyberManager.Common/I18n/Languages.cs has a
         catalog under src/CyberManager.Common/I18n/Locales and no extra catalog
         exists.
      2. Every catalog has exactly the reference key set, and no file repeats a key.
      3. No catalog value is empty or whitespace.
      4. Placeholders ({0}, {1:F1}, ...) appear in the same order in every catalog.
      5. Every catalog key is referenced by the code or by a XAML binding, so a
         rename cannot leave a key translating a feature that no longer exists.
      6. Every key referenced literally by the code or by a XAML binding exists
         in the reference catalog, so a missing translation cannot ship as the
         raw key name the fallback returns.
      7. No XAML attribute that renders text keeps a literal value, including
         AutomationProperties.Name and HelpText, which screen readers announce;
         code-behind assignments and AutomationProperties calls follow the same rule.
      8. CyberManager.iss declares the same languages as the registry, each with a
         [CustomMessages] block containing all five messages, and the language
         dialog is not suppressed.
      9. Every engine error code declared in EngineErrorCodes.cs names a catalog
         key, because the UI renders those codes instead of the engine's English
         diagnostics.

    The language list is read from Languages.cs, never duplicated here, so the
    guard and the runtime cannot disagree.

    Output follows the suite contract shared with CyberWall's check-i18n.ps1:
    one final block "Localization: N problem(s) found:" followed by
    "  <category padded to 32> <count>", most frequent first.

.PARAMETER Root
    Repository root. Defaults to the parent of the scripts folder.

.EXAMPLE
    powershell -NoProfile -File scripts/check-i18n.ps1
#>
[CmdletBinding()]
param(
    [string]$Root
)

$ErrorActionPreference = 'Stop'

if (-not $Root) {
    $Root = Split-Path -Parent $PSScriptRoot
}
$Root = [System.IO.Path]::GetFullPath($Root)

$registryPath = Join-Path $Root 'src\CyberManager.Common\I18n\Languages.cs'
$localesDir = Join-Path $Root 'src\CyberManager.Common\I18n\Locales'
$installerPath = Join-Path $Root 'CyberManager.iss'
$requiredMessages = @(
    'CreateShortcutGroup',
    'CyberManagerShortcut',
    'OptionsGroup',
    'RunAtStartup',
    'CloseBeforeUninstall'
)

$script:Failures = [ordered]@{}
$script:Checked = [ordered]@{
    Languages          = 0
    Catalogs           = 0
    Keys               = 0
    InstallerLanguages = 0
    InstallerMessages  = 0
}

function Add-Failure {
    param(
        [string]$Category,
        [int]$Count = 1
    )
    if ($Count -le 0) {
        return
    }
    if ($script:Failures.Contains($Category)) {
        $script:Failures[$Category] = $script:Failures[$Category] + $Count
    }
    else {
        $script:Failures[$Category] = $Count
    }
}

function Write-Detail {
    param([string]$Message)
    Write-Host "i18n:check: $Message"
}

function Read-Utf8Text {
    param([string]$Path)
    return [System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8)
}

function Get-SectionBody {
    param(
        [string]$Text,
        [string]$Name
    )
    $pattern = '(?ms)^[ \t]*\[' + [regex]::Escape($Name) + '\]\s*$(?<body>.*?)(?=^[ \t]*\[|\z)'
    $match = [regex]::Match($Text, $pattern)
    if ($match.Success) {
        return $match.Groups['body'].Value
    }
    return ''
}

function Get-NewLangField {
    param(
        [string]$Body,
        [string]$Name
    )
    $pattern = '\b' + [regex]::Escape($Name) + '\s*:\s*@?"(?<value>[^"]*)"'
    $match = [regex]::Match($Body, $pattern)
    if ($match.Success) {
        return $match.Groups['value'].Value
    }
    return $null
}

<#
    Reads the registry. Returns objects with Name (the C# property), Code,
    EnglishName, NativeName, InnoName and InnoMessagesFile, in file order.
#>
function Get-RegistryLanguages {
    param([string]$Path)

    $text = Read-Utf8Text $Path
    # The body runs to the closing `);` of the constructor. It cannot stop at the
    # first `)`: a native name such as "Português (Brasil)" contains one.
    $pattern = '(?s)public\s+static\s+Lang\s+(?<name>\w+)\s*\{\s*get;\s*\}\s*=\s*new\((?<body>.*?)\)\s*;'
    $languages = @()
    foreach ($match in [regex]::Matches($text, $pattern)) {
        $body = $match.Groups['body'].Value
        $languages += [pscustomobject]@{
            Name             = $match.Groups['name'].Value
            Code             = Get-NewLangField $body 'code'
            EnglishName      = Get-NewLangField $body 'englishName'
            NativeName       = Get-NewLangField $body 'nativeName'
            InnoName         = Get-NewLangField $body 'innoName'
            InnoMessagesFile = Get-NewLangField $body 'innoMessagesFile'
        }
    }

    # The All list is what the app actually offers; a definition missing from it
    # would be a language the installer and catalogs know and the UI does not.
    $allMatch = [regex]::Match($text, '(?s)All\s*\{\s*get;\s*\}\s*=\s*\[(?<list>[^\]]*)\]')
    if ($allMatch.Success) {
        $listed = @($allMatch.Groups['list'].Value -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
        $defined = @($languages | ForEach-Object { $_.Name })
        foreach ($name in $listed) {
            if ($defined -notcontains $name) {
                Write-Detail "Languages.All lists '$name', which is not defined in the registry."
                Add-Failure 'Registry inconsistencies'
            }
        }
        foreach ($name in $defined) {
            if ($listed -notcontains $name) {
                Write-Detail "Registry defines '$name' but Languages.All does not list it."
                Add-Failure 'Registry inconsistencies'
            }
        }
    }

    $defaultMatch = [regex]::Match($text, 'Default\s*=>\s*(?<name>\w+)')
    $defaultName = $null
    if ($defaultMatch.Success) {
        $defaultName = $defaultMatch.Groups['name'].Value
    }

    return [pscustomobject]@{
        Languages = $languages
        Default   = $defaultName
    }
}

<#
    Reads one catalog into an ordinal dictionary. Returns $null when the file
    does not exist and throws a descriptive message when it is not valid JSON.
#>
function Read-Catalog {
    param([string]$Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        return $null
    }

    $text = Read-Utf8Text $Path
    $parsed = $null
    try {
        $parsed = ConvertFrom-Json -InputObject $text
    }
    catch {
        throw "cannot parse JSON: $($_.Exception.Message)"
    }

    # ConvertFrom-Json collapses duplicate keys before this script can see them, so the
    # raw file is parsed separately: System.Text.Json keeps every occurrence, and the
    # second copy of a name is the duplicate.
    $raw = [System.Text.Json.JsonDocument]::Parse($text)
    try {
        $seen = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        $duplicates = @()
        foreach ($property in $raw.RootElement.EnumerateObject()) {
            if (-not $seen.Add($property.Name)) {
                $duplicates += $property.Name
            }
        }
        if ($duplicates.Count -gt 0) {
            throw "duplicate key '$($duplicates -join "', '")'"
        }
    }
    finally {
        $raw.Dispose()
    }

    $map = [System.Collections.Generic.Dictionary[string, string]]::new([System.StringComparer]::Ordinal)
    foreach ($property in $parsed.PSObject.Properties) {
        if ($property.Value -isnot [string]) {
            throw "key '$($property.Name)' is not a string"
        }
        $map[$property.Name] = $property.Value
    }
    return , $map
}

function Get-PlaceholderSignature {
    param([string]$Text)
    $values = @()
    foreach ($match in [regex]::Matches($Text, '\{\d+(?::[^}]*)?\}')) {
        $values += $match.Value
    }
    return ($values -join ',')
}

function Format-Sample {
    param([string[]]$Items, [int]$Limit = 8)
    $shown = @($Items | Select-Object -First $Limit)
    $text = $shown -join ', '
    if ($Items.Count -gt $Limit) {
        $text += " (+$($Items.Count - $Limit) more)"
    }
    return $text
}

function Print-Summary {
    if ($script:Failures.Count -eq 0) {
        return
    }

    $total = 0
    $entries = @()
    $order = 0
    foreach ($category in $script:Failures.Keys) {
        $count = $script:Failures[$category]
        $total += $count
        $entries += [pscustomobject]@{ Name = $category; Count = $count; Order = $order }
        $order++
    }

    Write-Host ''
    Write-Host "Localization: $total problem(s) found:"
    $sorted = $entries |
        Sort-Object -Property @{ Expression = { $_.Count }; Descending = $true },
                              @{ Expression = { $_.Order }; Descending = $false }
    foreach ($entry in $sorted) {
        Write-Host ('  {0,-32} {1}' -f $entry.Name, $entry.Count)
    }
}

# ---------------------------------------------------------------------------
# Inputs. Missing files are reported as coverage failures: the guard refuses to
# call an empty scan clean.
# ---------------------------------------------------------------------------

if (-not (Test-Path -LiteralPath $registryPath)) {
    Write-Host "i18n:check: registry not found at $registryPath"
    Add-Failure 'Guard coverage'
}
if (-not (Test-Path -LiteralPath $localesDir)) {
    Write-Host "i18n:check: locales folder not found at $localesDir"
    Add-Failure 'Guard coverage'
}
if (-not (Test-Path -LiteralPath $installerPath)) {
    Write-Host "i18n:check: installer script not found at $installerPath"
    Add-Failure 'Guard coverage'
}
if ($script:Failures.Count -gt 0) {
    Print-Summary
    exit 1
}

$registry = Get-RegistryLanguages $registryPath
$languages = @($registry.Languages)
$script:Checked.Languages = $languages.Count

if ($languages.Count -eq 0) {
    Write-Host "i18n:check: the registry declares no language; the catalog walk would be vacuous."
    Add-Failure 'Guard coverage'
}
if (-not $registry.Default) {
    Write-Host "i18n:check: the registry does not declare Default."
    Add-Failure 'Guard coverage'
}
if ($registry.Default) {
    $defaultNames = @($languages | ForEach-Object { $_.Name })
    if ($defaultNames -notcontains $registry.Default) {
        Write-Host "i18n:check: Default points at '$($registry.Default)', which is not a registry language."
        Add-Failure 'Guard coverage'
    }
}
if ($script:Failures.Count -gt 0) {
    Print-Summary
    exit 1
}

foreach ($language in $languages) {
    if (-not $language.Code -or -not $language.InnoName -or -not $language.InnoMessagesFile) {
        Write-Detail "registry entry '$($language.Name)' is missing code, innoName or innoMessagesFile."
        Add-Failure 'Registry inconsistencies'
    }
}

# ---------------------------------------------------------------------------
# Catalogs.
# ---------------------------------------------------------------------------

$catalogs = [ordered]@{}
$expectedFiles = @()
foreach ($language in $languages) {
    if (-not $language.Code) {
        continue
    }
    $fileName = $language.Code + '.json'
    $expectedFiles += $fileName
    $path = Join-Path $localesDir $fileName
    try {
        $catalog = Read-Catalog $path
    }
    catch {
        Write-Detail "$fileName is invalid: $($_.Exception.Message)"
        Add-Failure 'Invalid catalogs'
        continue
    }
    if ($null -eq $catalog) {
        Write-Detail "$fileName is missing for language '$($language.Code)'."
        Add-Failure 'Missing catalogs'
        continue
    }
    $catalogs[$language.Code] = $catalog
}

foreach ($file in Get-ChildItem -LiteralPath $localesDir -Filter '*.json' -File) {
    if ($expectedFiles -notcontains $file.Name) {
        Write-Detail "$($file.Name) does not belong to any registry language."
        Add-Failure 'Unexpected catalogs'
    }
}

$defaultCode = $null
foreach ($language in $languages) {
    if ($language.Name -eq $registry.Default) {
        $defaultCode = $language.Code
    }
}

$reference = $null
if ($defaultCode -and $catalogs.Contains($defaultCode)) {
    $reference = $catalogs[$defaultCode]
}
elseif ($catalogs.Count -gt 0) {
    foreach ($code in $catalogs.Keys) {
        $reference = $catalogs[$code]
        break
    }
}

if ($null -eq $reference) {
    Write-Host "i18n:check: no catalog could be read; the key and placeholder checks cannot run."
    Add-Failure 'Guard coverage'
    Print-Summary
    exit 1
}

$referenceKeys = @($reference.Keys)
$script:Checked.Keys = $referenceKeys.Count
$script:Checked.Catalogs = $catalogs.Count

foreach ($code in $catalogs.Keys) {
    $catalog = $catalogs[$code]

    $missing = @($referenceKeys | Where-Object { -not $catalog.ContainsKey($_) })
    if ($missing.Count -gt 0) {
        Write-Detail "$code.json is missing $($missing.Count) key(s): $(Format-Sample $missing)"
        Add-Failure 'Key set mismatch' $missing.Count
    }

    $extra = @($catalog.Keys | Where-Object { -not $reference.ContainsKey($_) })
    if ($extra.Count -gt 0) {
        Write-Detail "$code.json has $($extra.Count) key(s) the reference does not: $(Format-Sample $extra)"
        Add-Failure 'Key set mismatch' $extra.Count
    }

    $empty = @()
    $badPlaceholders = @()
    foreach ($key in $catalog.Keys) {
        $value = $catalog[$key]
        if ([string]::IsNullOrWhiteSpace($value)) {
            $empty += $key
            continue
        }
        if ($reference.ContainsKey($key)) {
            $expected = Get-PlaceholderSignature $reference[$key]
            $actual = Get-PlaceholderSignature $value
            if ($expected -cne $actual) {
                $badPlaceholders += $key
            }
        }
    }

    if ($empty.Count -gt 0) {
        Write-Detail "$code.json has $($empty.Count) empty value(s): $(Format-Sample $empty)"
        Add-Failure 'Empty translations' $empty.Count
    }
    if ($badPlaceholders.Count -gt 0) {
        Write-Detail "$code.json has $($badPlaceholders.Count) placeholder mismatch(es): $(Format-Sample $badPlaceholders)"
        Add-Failure 'Placeholder mismatch' $badPlaceholders.Count
    }
}

# Keys composed at runtime (for example "GitHubStar$result") are not written
# literally anywhere, so a prefix is the only honest reference to look for.
# "Priority{enum}" composes the priority column's keys the same way.
$dynamicKeyPrefixes = @('GitHubStar', 'Priority', 'SuitePitch')

# ---------------------------------------------------------------------------
# Dead keys.
# ---------------------------------------------------------------------------

# A catalog entry nothing reads is dead weight: it keeps translating a feature
# that no longer exists and hides renames, because a stale key and a missing one
# look the same in the UI. Code reads keys as "Key"; XAML reads them as [Key]
# inside a binding, so both forms count as a use.
$srcDir = Join-Path $Root 'src'
if (Test-Path -LiteralPath $srcDir) {
    $sources = Get-ChildItem -LiteralPath $srcDir -Recurse -File -Include '*.cs', '*.xaml' |
        Where-Object { $_.FullName -notmatch '[\\/]Locales[\\/]' }
    if ($sources.Count -gt 0) {
        $corpus = ($sources | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }) -join "`n"
        # Comments are not uses: strip full-line comments and XAML comment blocks so a key
        # mentioned only in documentation does not survive the dead-key scan. The
        # missing-key check below reuses this same corpus.
        $corpus = [regex]::Replace($corpus, '(?m)^\s*(///|//).*$', '')
        $corpus = [regex]::Replace($corpus, '(?s)<!--.*?-->', '')
        $dead = @($referenceKeys | Where-Object {
                $key = $_
                $dynamic = @($dynamicKeyPrefixes | Where-Object {
                        $key.StartsWith($_, [System.StringComparison]::Ordinal) -and
                        ($corpus.Contains('"' + $_ + '{') -or $corpus.Contains('"' + $_ + '_" + '))
                    }).Count -gt 0
                -not $dynamic -and
                $corpus -notmatch ('"' + [regex]::Escape($key) + '"') -and
                $corpus -notmatch ('\[' + [regex]::Escape($key) + '\]')
            })
        if ($dead.Count -gt 0) {
            Write-Detail "$($dead.Count) catalog key(s) are not referenced by any source: $(Format-Sample $dead)"
            Add-Failure 'Dead keys' $dead.Count
        }
    }
    else {
        Write-Host "i18n:check: no .cs or .xaml file under src; the dead-key check would be vacuous."
        Add-Failure 'Guard coverage'
    }
}

# ---------------------------------------------------------------------------
# Missing catalog keys (code -> catalog).
# ---------------------------------------------------------------------------

# The dead-key check runs catalog -> code. This one runs the other direction:
# every key referenced literally by a Strings.T call or a {Binding [Key]} must
# exist in the reference catalog, because Strings.T falls back to the key
# itself and a missing translation ships as a raw identifier to the user and
# to screen readers. Comments are stripped first so documentation examples do
    # not count as references. Keys composed at runtime never appear as a
    # literal reference, so this check cannot see them; the dead-key check
    # above already gives their prefixes an honest way to count as a use.
if ((Test-Path -LiteralPath $srcDir) -and ($sources.Count -gt 0)) {
    # The dead-key section already built and stripped this corpus; reusing it keeps the
    # two directions honest about what counts as a reference.
    $codeCorpus = $corpus
    $referenced = @()
    foreach ($match in [regex]::Matches($codeCorpus, 'Strings\.T\("([A-Za-z][A-Za-z0-9_]*)"')) {
        $referenced += $match.Groups[1].Value
    }
    foreach ($match in [regex]::Matches($codeCorpus, '\{Binding \[([A-Za-z][A-Za-z0-9_]*)\]')) {
        $referenced += $match.Groups[1].Value
    }
    $referenced = @($referenced | Sort-Object -Unique)
    $unresolved = @($referenced | Where-Object { -not $reference.ContainsKey($_) })
    if ($unresolved.Count -gt 0) {
        Write-Detail "$($unresolved.Count) referenced key(s) are missing from the reference catalog: $(Format-Sample $unresolved)"
        Add-Failure 'Missing catalog keys' $unresolved.Count
    }
}

# ---------------------------------------------------------------------------
# Engine error codes.
# ---------------------------------------------------------------------------

# ProcessActions returns a stable error code next to its English diagnostics and the
# UI localizes that code, so every constant value declared in EngineErrorCodes.cs must
# exist in the reference catalog; a code without a translation would reach the user as
# the raw constant name.
$engineErrorCodesPath = Join-Path $Root 'src\CyberManager.Core\Engine\EngineErrorCodes.cs'
if (Test-Path -LiteralPath $engineErrorCodesPath) {
    $codesText = Read-Utf8Text $engineErrorCodesPath
    $declaredCodes = @()
    foreach ($match in [regex]::Matches($codesText, 'const\s+string\s+\w+\s*=\s*"([A-Za-z][A-Za-z0-9_]*)"')) {
        $declaredCodes += $match.Groups[1].Value
    }
    if ($declaredCodes.Count -eq 0) {
        Write-Host "i18n:check: EngineErrorCodes.cs declares no error code; the check would be vacuous."
        Add-Failure 'Guard coverage'
    }
    $missingCodes = @($declaredCodes | Where-Object { -not $reference.ContainsKey($_) } | Sort-Object -Unique)
    if ($missingCodes.Count -gt 0) {
        Write-Detail "$($missingCodes.Count) engine error code(s) have no catalog key: $(Format-Sample $missingCodes)"
        Add-Failure 'Missing catalog keys' $missingCodes.Count
    }
}
else {
    Write-Host "i18n:check: EngineErrorCodes.cs not found; the engine error code check cannot run."
    Add-Failure 'Guard coverage'
}

# ---------------------------------------------------------------------------
# Hardcoded visible text in XAML.
# ---------------------------------------------------------------------------

# Every attribute that renders text to the user must read the catalog. A literal
# here ships the same words in every language, which is exactly the state the
# migration removes. Accessibility names count: they are what a screen reader
# announces, so a literal there is user-visible text. Window and control titles
# count as well: they appear in the taskbar, Alt+Tab and screen readers.
$allowedLiterals = @(
    '^[^A-Za-zÀ-ÿ]*$',
    '^(CyberManager|CyberGems|Cyber|Manager|PID|CPU|RAM|INFO|EN|ES|DE|FR|IT|PT-BR)$',
    '^©.*$',
    '^C:\\.*$',
    '^[▲▼↓↑]?\s*\d+(\.\d+)?\s*(B|KB|MB|GB)(/s)?$',
    '^-?\d+(\.\d+)?\s*(ms|s|%)$',
    '^\d{1,2}:\d{2}$',
    '^Version v\d+\.\d+\.\d+$',
    '^CyberManager v\d+\.\d+\.\d+$',
    '^([A-Z][A-Za-z0-9]* \+ )+[A-Z0-9]+$',
    '^(Esc|Enter|Tab|Space)$',
    '^CPU %$',
    '^I/O$',
    '^\d+(\.\d+)?px$'
)
# Keys composed at runtime (for example "GitHubStar$result") are not written
# literally anywhere, so a prefix is the only honest reference to look for.
$literalPattern = "\b(Text|Content|Header|ToolTip|Title|Caption|Watermark|AutomationProperties\.Name|AutomationProperties\.HelpText)=(?<q>""|')(?<value>[^""']*)(\k<q>)"

if (Test-Path -LiteralPath $srcDir) {
    $literals = @()
    $xamlFiles = @(Get-ChildItem -LiteralPath $srcDir -Recurse -File -Filter '*.xaml' |
            Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' })
    foreach ($file in $xamlFiles) {
        $text = Read-Utf8Text $file.FullName
        foreach ($match in [regex]::Matches($text, $literalPattern)) {
            $value = $match.Groups['value'].Value
            # A binding, a resource or an empty value carries no literal text.
            if (-not $value -or $value.StartsWith('{')) {
                continue
            }
            $trimmed = $value.Trim()
            $allowed = $false
            foreach ($rule in $allowedLiterals) {
                if ($trimmed -match $rule) {
                    $allowed = $true
                    break
                }
            }
            if (-not $allowed) {
                $literals += "$($file.Name): $($match.Groups[1].Value)=`"$value`""
            }
        }
    }

    if ($literals.Count -gt 0) {
        Write-Detail "$($literals.Count) hardcoded XAML literal(s): $(Format-Sample $literals)"
        Add-Failure 'Hardcoded XAML text' $literals.Count
    }
}

# ---------------------------------------------------------------------------
# Hardcoded visible text in code-behind.
# ---------------------------------------------------------------------------

# The XAML rule applies to code-behind as well: a user-facing Text/Content/Header/
# ToolTip/Title/Caption/Watermark assignment, or an AutomationProperties name/help-text call,
# that keeps a literal string ships the same words in every language. Strings.T calls
# and interpolated values do not match these patterns.
$codeLiteralPatterns = @(
    '\.(?:Text|Content|Header|ToolTip|Caption|Watermark)\s*=\s*"(?<value1>[^"]*)"',
    '(?<![A-Za-z0-9_])Title\s*=\s*"(?<value1>[^"]*)"',
    'AutomationProperties\.Set(?:Name|HelpText)\(\s*[^,()]+,\s*"(?<value2>[^"]*)"'
)

if (Test-Path -LiteralPath $srcDir) {
    $codeLiterals = @()
    $codeFiles = @(Get-ChildItem -LiteralPath $srcDir -Recurse -File -Filter '*.cs' |
            Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' -and $_.FullName -notmatch '[\\/]Locales[\\/]' })
    foreach ($file in $codeFiles) {
        $text = Read-Utf8Text $file.FullName
        foreach ($pattern in $codeLiteralPatterns) {
            foreach ($match in [regex]::Matches($text, $pattern)) {
                $value = if ($match.Groups['value1'].Success) { $match.Groups['value1'].Value } else { $match.Groups['value2'].Value }
                # An empty value or a binding carries no literal text.
                if (-not $value -or $value.StartsWith('{')) {
                    continue
                }
                $allowed = $false
                foreach ($rule in $allowedLiterals) {
                    if ($value.Trim() -match $rule) {
                        $allowed = $true
                        break
                    }
                }
                if (-not $allowed) {
                    $codeLiterals += "$($file.Name): `"$value`""
                }
            }
        }
    }

    if ($codeLiterals.Count -gt 0) {
        Write-Detail "$($codeLiterals.Count) hardcoded code-behind literal(s): $(Format-Sample $codeLiterals)"
        Add-Failure 'Hardcoded code-behind text' $codeLiterals.Count
    }
}

# ---------------------------------------------------------------------------
# Installer.
# ---------------------------------------------------------------------------

$installerText = Read-Utf8Text $installerPath
$languageBody = Get-SectionBody $installerText 'Languages'
$messageBody = Get-SectionBody $installerText 'CustomMessages'
$setupBody = Get-SectionBody $installerText 'Setup'

$installerLanguages = @()
foreach ($match in [regex]::Matches($languageBody, '(?m)^[ \t]*Name:\s*"(?<name>[^"]+)"\s*;\s*MessagesFile:\s*"(?<file>[^"]+)"')) {
    $installerLanguages += [pscustomobject]@{
        Name = $match.Groups['name'].Value
        File = $match.Groups['file'].Value
    }
}
$script:Checked.InstallerLanguages = $installerLanguages.Count

if ($installerLanguages.Count -eq 0) {
    Write-Host "i18n:check: CyberManager.iss declares no [Languages] entry; the installer check would be vacuous."
    Add-Failure 'Guard coverage'
}

$messages = @{}
foreach ($match in [regex]::Matches($messageBody, '(?m)^[ \t]*(?<lang>[A-Za-z0-9_]+)\.(?<key>[A-Za-z0-9_]+)[ \t]*=[ \t]*(?<value>.*)$')) {
    $languageName = $match.Groups['lang'].Value.ToLowerInvariant()
    $key = $match.Groups['key'].Value
    if (-not $messages.ContainsKey($languageName)) {
        $messages[$languageName] = @{}
    }
    $messages[$languageName][$key] = $match.Groups['value'].Value.Trim()
    $script:Checked.InstallerMessages = $script:Checked.InstallerMessages + 1
}

# Every registry language must be declared exactly once, with the same isl file.
foreach ($language in $languages) {
    if (-not $language.InnoName) {
        continue
    }
    $declared = @($installerLanguages | Where-Object { $_.Name -eq $language.InnoName })
    if ($declared.Count -eq 0) {
        Write-Detail "CyberManager.iss has no [Languages] entry named '$($language.InnoName)' ($($language.Code))."
        Add-Failure 'Installer language mismatch'
        continue
    }
    if ($declared.Count -gt 1) {
        Write-Detail "CyberManager.iss declares '$($language.InnoName)' $($declared.Count) times."
        Add-Failure 'Installer language mismatch' ($declared.Count - 1)
    }
    if ($declared[0].File -ne $language.InnoMessagesFile) {
        Write-Detail "'$($language.InnoName)' uses '$($declared[0].File)' instead of '$($language.InnoMessagesFile)'."
        Add-Failure 'Installer language mismatch'
    }

    $available = @()
    if ($messages.ContainsKey($language.InnoName)) {
        $available = $messages[$language.InnoName]
    }
    foreach ($key in $requiredMessages) {
        if (-not $available.ContainsKey($key) -or [string]::IsNullOrWhiteSpace($available[$key])) {
            Write-Detail "CyberManager.iss has no $($language.InnoName).$key message."
            Add-Failure 'Missing installer messages'
        }
    }
}

# A message can reach the user two ways: `{cm:Name}` in a section, or
# CustomMessage('Name') from the Pascal Script. Checking only the first form
# would report CloseBeforeUninstall as unused.
$messageReferences = @()
foreach ($match in [regex]::Matches($installerText, '\{cm:([A-Za-z0-9_]+)')) {
    $messageReferences += $match.Groups[1].Value
}
foreach ($match in [regex]::Matches($installerText, "CustomMessage\(\s*'([A-Za-z0-9_]+)'")) {
    $messageReferences += $match.Groups[1].Value
}
$messageReferences = @($messageReferences | Sort-Object -Unique)
foreach ($key in $requiredMessages) {
    if ($messageReferences -notcontains $key) {
        Write-Detail "CyberManager.iss translates '$key' but never shows it: no {cm:$key} and no CustomMessage('$key')."
        Add-Failure 'Unreferenced installer messages'
    }
}

# No language outside the registry, and no message block for one.
foreach ($declared in $installerLanguages) {
    $known = @($languages | Where-Object { $_.InnoName -eq $declared.Name })
    if ($known.Count -eq 0) {
        Write-Detail "CyberManager.iss declares '$($declared.Name)', which the registry does not know."
        Add-Failure 'Installer language mismatch'
    }
}
foreach ($languageName in $messages.Keys) {
    $known = @($languages | Where-Object { $_.InnoName -eq $languageName })
    if ($known.Count -eq 0) {
        Write-Detail "CyberManager.iss has [CustomMessages] for '$languageName', which is not a declared language."
        Add-Failure 'Installer language mismatch'
    }
}

$dialogMatch = [regex]::Match($setupBody, '(?m)^[ \t]*ShowLanguageDialog[ \t]*=[ \t]*(?<value>\S+)')
if ($dialogMatch.Success -and $dialogMatch.Groups['value'].Value.Trim().ToLowerInvariant() -eq 'no') {
    Write-Detail 'ShowLanguageDialog=no hides the language selector on every install.'
    Add-Failure 'Language dialog suppressed'
}

# ---------------------------------------------------------------------------
# Result.
# ---------------------------------------------------------------------------

if ($script:Failures.Count -gt 0) {
    Print-Summary
    exit 1
}

Write-Host ("Localization: {0} languages, {1} catalogs, {2} keys, {3} installer languages, {4} installer messages; no problems found." -f `
        $script:Checked.Languages, $script:Checked.Catalogs, $script:Checked.Keys, `
        $script:Checked.InstallerLanguages, $script:Checked.InstallerMessages)
exit 0
