# Rebuild the CC0 ink collection offline from the exact archive reviewed here.
# Run in PowerShell 7. The application and its build do not need this script.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Archive)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$Archive = (Resolve-Path -LiteralPath $Archive).Path
$expected = '5E0C41C70A4BF54FB7607520EFDA9A1D03A92082E258EC83C6F95C6730B27D85'
if ((Get-FileHash -LiteralPath $Archive -Algorithm SHA256).Hash -ne $expected) {
    throw 'Unexpected archive. Review its provenance, artwork and license before changing the approved SHA-256.'
}
$root = Join-Path $PSScriptRoot '../assets'
$folder = Join-Path $root 'stamps'
New-Item -ItemType Directory -Path $folder -Force | Out-Null

# Only curated entries, never the SVG, SWF, shortcuts, sheet, or lower-resolution copies.
$selection = @'
source,id,nameFr,category
castle,keep,Donjon fortifié,fortifications
castleTall,twin-towers,Tours jumelles,fortifications
castleWide,royal-castle,Château royal,fortifications
castleWideLow,fortress,Forteresse,fortifications
tower,battlement,Rempart crénelé,fortifications
towerTall,guard-tower,Tour de garde,fortifications
towerWatch,watch-post,Guérite,fortifications
watchtower,wooden-watchtower,Mirador en bois,fortifications
wall,curtain-wall,Courtine,fortifications
gate,portcullis,Herse,fortifications
fence,fence,Clôture,fortifications
house,cottage,Chaumière,settlements
houseChimney,chimney-house,Maison à cheminée,settlements
houseSmall,hut,Cabane,settlements
houseTall,town-house,Maison de ville,settlements
houseViking,longhouse,Maison longue,settlements
houses,hamlet,Hameau,settlements
tent,pavilion,Pavillon,settlements
tipi,tipi,Tipi,settlements
campfire,campfire,Feu de camp,settlements
church,chapel,Chapelle,landmarks
churchLarge,abbey,Abbaye,landmarks
graveyard,graveyard,Cimetière,landmarks
mill,windmill,Moulin à vent,landmarks
waterWheel,watermill,Moulin à eau,landmarks
mine,mine,Mine,landmarks
stable,stable,Écurie,landmarks
well,well,Puits,landmarks
ruins,standing-stones,Mégalithes,landmarks
pyramid,pyramid,Pyramide,landmarks
skull,skull-rock,Rocher du crâne,landmarks
bridge,stone-bridge,Pont de pierre,water
bridgeRope,rope-bridge,Pont de corde,water
ship,sailing-ship,Voilier,water
lighthouse,lighthouse,Phare,water
dock,pier,Jetée,water
lake,lake,Lac,water
lakeRound,pond,Étang,water
textureWater,waves,Vaguelettes,water
bush,bush,Buisson,flora
cactus,saguaro,Cactus,flora
cactusLarge,cactus-pair,Duo de cactus,flora
palm,palm,Palmier,flora
palmLarge,date-palm,Dattier,flora
treePine,spruce,Épicéa,flora
treePineLarge,fir,Sapin,flora
treePines,pine-grove,Bosquet de pins,flora
treePinesSmall,spruce-forest,Forêt de conifères,flora
treePineTallLarge,high-pine,Pin élancé,flora
treeTall,poplar,Peuplier,flora
rocks,mesa,Plateau rocheux,relief
rocksA,crags,Escarpement,relief
rocksB,butte,Butte rocheuse,relief
rocksMountain,peaks,Cimes,relief
rocksTall,ridge,Crête,relief
vulcano,volcano,Volcan,relief
compass,compass-rose,Rose des vents,symbols
banner,pennant,Oriflamme,symbols
flag,flag,Drapeau,symbols
chest,treasure,Trésor,symbols
'@ | ConvertFrom-Csv

$zip = [System.IO.Compression.ZipFile]::OpenRead($Archive)
try {
    [System.IO.Compression.ZipFileExtensions]::ExtractToFile(
        $zip.GetEntry('License.txt'), (Join-Path $root 'kenney-license.txt'), $true)
    $catalog = foreach ($row in $selection) {
        $entry = $zip.GetEntry("PNG/Retina/$($row.source).png")
        $id = "kenney-$($row.id)"
        $file = Join-Path $folder "$id.png"
        [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $file, $true)
        $bytes = [System.IO.File]::ReadAllBytes($file)
        $name = $row.id.Replace('-', ' ')
        [ordered]@{
            id = $id
            name = $name.Substring(0,1).ToUpperInvariant() + $name.Substring(1)
            nameFr = $row.nameFr
            path = "stamps/$id.png"
            category = $row.category
            author = 'Kenney'
            source = 'https://opengameart.org/content/cartography-pack'
            sourceEntry = $entry.FullName
            license = 'CC0-1.0'
            redistributionAllowed = $true
            commercialUseAllowed = $true
            attributionRequired = $false
            collection = 'ZH Ancient Parchment'
            width = $bytes[18] * 256 + $bytes[19]
            height = $bytes[22] * 256 + $bytes[23]
            sha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
        }
    }
    if (($catalog.id | Sort-Object -Unique).Count -ne $catalog.Count -or
        ($catalog.sha256 | Sort-Object -Unique).Count -ne $catalog.Count) {
        throw 'Duplicate id or PNG detected.'
    }
    ConvertTo-Json -InputObject $catalog -Depth 4 |
        Set-Content -LiteralPath (Join-Path $root 'kenney-catalog.json') -Encoding utf8NoBOM
    Write-Output "Imported $($catalog.Count) distinct PNGs."
}
finally { $zip.Dispose() }
