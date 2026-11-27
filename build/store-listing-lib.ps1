# store-listing-lib.ps1 - reads build\msix\store-listing.md, the source of the Store listing's text (PB91,
# after claude-tray's T412). Loaded with ". .\store-listing-lib.ps1" by the scripts that submit the
# listing, so every one of them reads the same text the same way.

# A line "headline | smaller line" becomes its two parts; the [brackets] in the headline stay, because
# they mark the words drawn in the accent colour.
function Split-StoreLine([string]$line, [string]$code) {
    $parts = $line -split ' \| ', 2
    if ($parts.Count -ne 2) { throw "section $code - '$line' has no ' | ' before its smaller line" }
    return [pscustomobject]@{ Headline = $parts[0].Trim(); Subline = $parts[1].Trim() }
}

# Each "## <Language> (xx-yy)" section becomes one entry: short description, description, features,
# screenshots (headline, smaller line and the Store's caption, the headline without brackets), keywords,
# copyright, the badge and the trailer's three lines.
function Read-StoreListing {
    $utf8 = New-Object Text.UTF8Encoding $false
    $md = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'msix\store-listing.md'), $utf8) -replace "`r`n", "`n"
    $langs = @{}
    foreach ($m in [regex]::Matches($md, '(?ms)^## [^\n]*\(([a-z]{2}-[a-z]{2})\)\n(.*?)(?=^## |\z)')) {
        $code = $m.Groups[1].Value
        $body = $m.Groups[2].Value
        # Blocks under a bold-only header: short description, description, features, captions, in order.
        $blocks = [regex]::Matches($body, '(?ms)^\*\*[^*\n:]+\*\*\n\n(.*?)(?=^\*\*|\z)') | ForEach-Object { $_.Groups[1].Value.Trim() }
        # "**Label:** value" lines, in order: keywords, copyright, badge, the trailer's opening, its local
        # claim, and its closing line.
        $inline = [regex]::Matches($body, '(?m)^\*\*[^*\n]+?:\*\* (.+)$') | ForEach-Object { $_.Groups[1].Value.Trim() }
        if ($blocks.Count -ne 4 -or $inline.Count -ne 6) { throw "section $code is out of shape: $($blocks.Count) blocks of 4, $($inline.Count) labels of 6" }

        $shots = @(($blocks[3] -split "\n") | Where-Object { $_ -match '^\d+\. ' } | ForEach-Object {
                $s = Split-StoreLine ($_ -replace '^\d+\. ', '') $code
                $s | Add-Member -NotePropertyName Caption -NotePropertyValue (($s.Headline -replace '[\[\]]', '').Trim()) -PassThru
            })

        # The .md wraps paragraphs at about 100 columns; in the Store each paragraph is one line.
        $paras = ($blocks[1] -split "\n\n") | ForEach-Object { ($_ -split "\n") -join ' ' }
        $langs[$code] = @{
            Short       = (($blocks[0] -split "\n") -join ' ')
            Description = ($paras -join "`r`n`r`n")
            Features    = @(($blocks[2] -split "\n") | Where-Object { $_ -match '^- ' } | ForEach-Object { $_.Substring(2).Trim() })
            Shots       = $shots
            Captions    = @($shots | ForEach-Object { $_.Caption })
            Keywords    = @($inline[0] -split ',\s*')
            Copyright   = $inline[1]
            Badge       = $inline[2]
            Opening     = (Split-StoreLine $inline[3] $code)
            Local       = (Split-StoreLine $inline[4] $code)
            TrailerEnd  = $inline[5]
        }
    }
    return $langs
}
