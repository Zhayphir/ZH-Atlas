# Rebuild ZH Isometric Miniatures from Kenney's reviewed CC0 archives.
# Use PowerShell 7 on Windows. No download, no executable content from the archives.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Dungeon,
    [Parameter(Mandatory)][string]$Library,
    [Parameter(Mandatory)][string]$Farm
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing.Common

# Strip only fully transparent sprite padding. The source pixels are never resampled.
if (-not ('ZHAtlas.SpriteBounds' -as [type])) {
    Add-Type -TypeDefinition @'
namespace ZHAtlas {
    public static class SpriteBounds {
        public static int[] Find(byte[] data, int width, int height, int stride) {
            int left = width, top = height, right = -1, bottom = -1;
            for (int y = 0; y < height; ++y)
            for (int x = 0; x < width; ++x) {
                if (data[y * stride + x * 4 + 3] == 0) continue;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < top) top = y;
                if (y > bottom) bottom = y;
            }
            if (right < left || bottom < top) throw new System.IO.InvalidDataException("Empty sprite");
            return new[] { left, top, right-left+1, bottom-top+1 };
        }
    }
}
'@
}
$selection = @'
pack,entry,slug,fr
dungeon,barrelsStacked,stacked-barrels,Pile de tonneaux
dungeon,barrels,barrel-group,Barriques debout
dungeon,barrel,barrel,Tonneau
dungeon,bridgeBroken,broken-bridge,Passerelle rompue
dungeon,bridge,plank-bridge,Passerelle de bois
dungeon,chair,tavern-chair,Chaise de taverne
dungeon,chestClosed,closed-chest,Coffre fermé
dungeon,chestOpen,open-chest,Coffre ouvert
dungeon,dirtTiles,scattered-pavers,Dalles dispersées
dungeon,dirt,dirt-floor,Terre battue
dungeon,planksBroken,broken-planks,Solives brisées
dungeon,planksHole,trapdoor-opening,Ouverture de trappe
dungeon,planks,wood-floor,Plancher
dungeon,stairsAged,worn-stairs,Escalier usé
dungeon,stairsCorner,corner-stairs,Escalier en angle
dungeon,stairsSpiral,spiral-stairs,Escalier en colimaçon
dungeon,stairs,stone-stairs,Escalier de pierre
dungeon,stoneColumnWood,timbered-column,Pilier de bois sur socle
dungeon,stoneColumn,stone-column,Colonne de pierre
dungeon,stoneCorner,curved-paving,Angle de dallage arrondi
dungeon,stoneInset,recessed-paving,Dallage en creux
dungeon,stoneLeft,paving-corner,Angle de dallage
dungeon,stoneMissingTiles,missing-pavers,Dallage lacunaire
dungeon,stoneSideUneven,worn-paving-edge,Bordure de dalles usées
dungeon,stoneSide,paving-edge,Bordure de dalles
dungeon,stoneSteps,stone-dais,Estrade à degrés
dungeon,stoneStep,stone-step,Marche de pierre
dungeon,stoneTile,loose-tile,Dalle descellée
dungeon,stoneUneven,uneven-paving,Pavage disjoint
dungeon,stoneWallAgedLeft,eroded-wall,Mur érodé
dungeon,stoneWallArchway,stone-arch,Arcade de pierre
dungeon,stoneWallBrokenLeft,collapsed-wall,Mur effondré
dungeon,stoneWallBroken,breach,Brèche dans le mur
dungeon,stoneWallColumnIn,buttressed-wall,Mur à contrefort
dungeon,stoneWallCorner,stone-corner,Angle de mur en pierre
dungeon,stoneWallDoorBars,cell-door,Porte de cachot
dungeon,stoneWallDoorClosed,closed-oak-door,Porte de chêne fermée
dungeon,stoneWallDoorOpen,open-oak-door,Porte de chêne ouverte
dungeon,stoneWallDoor,arched-doorway,Passage voûté
dungeon,stoneWallGateBars,portcullis,Herse abaissée
dungeon,stoneWallGateClosed,closed-gates,Portail de forteresse fermé
dungeon,stoneWallGateOpen,open-gates,Portail de forteresse ouvert
dungeon,stoneWallGate,stone-gateway,Passage de forteresse
dungeon,stoneWallHalf,parapet,Parapet
dungeon,stoneWallHole,pierced-wall,Mur perforé
dungeon,stoneWallRoundBroken,damaged-apse,Abside en ruines
dungeon,stoneWallRoundWindow,oculus-window,Œil-de-bœuf
dungeon,stoneWallRound,curved-wall,Mur incurvé
dungeon,stoneWallStructure,wood-awning,Auvent sur piliers
dungeon,stoneWallTop,battlements,Créneaux
dungeon,stoneWallWindowBars,barred-window,Fenêtre à barreaux
dungeon,stoneWallWindow,stone-window,Fenêtre de pierre
dungeon,stoneWall,stone-wall,Mur de pierre
dungeon,stone,stone-floor,Dallage de pierre
dungeon,tableChairsBroken,broken-furniture,Mobilier brisé
dungeon,tableRoundChairs,round-table-and-chairs,Table ronde avec chaises
dungeon,tableRoundItemsChairs,laid-table,Table garnie
dungeon,tableRound,round-table,Table ronde
dungeon,tableShortChairs,tavern-table,Table de taverne
dungeon,tableShort,workbench,Établi
dungeon,woodenCrates,crate-stack,Caisses empilées
dungeon,woodenCrate,crate,Caisse de bois
dungeon,woodenPile,storage-pile,Réserve de provisions
dungeon,woodenSupportBeams,beam-frame,Portique renforcé
dungeon,woodenSupportsBlock,timber-frame,Ossature sur quatre piliers
dungeon,woodenSupports,wood-posts,Poteaux jumelés
library,bookcaseBooksLadder,ladder-bookshelf,Étagère avec échelle
library,bookcaseBooks,bookshelf,Étagère de livres
library,bookcaseDestroyed,ruined-bookshelf,Étagère brisée
library,bookcaseEmpty,empty-bookshelf,Étagère vide
library,bookcaseFallen,fallen-bookshelf,Étagère renversée
library,bookcaseGlass,glass-bookcase,Bibliothèque vitrée
library,bookcaseHalfBooks,book-cabinet,Meuble à livres
library,bookcaseHalfEmpty,empty-cabinet,Meuble bas vide
library,bookcaseHalfWideBooks,low-bookcase,Bibliothèque basse
library,bookcaseWideBooksDesk,writing-desk,Bureau de scribe
library,bookcaseWideBooksLadder,archive-ladder,Archives avec échelle
library,bookcaseWideBooks,archive-shelves,Rayonnages d’archives
library,bookcaseWideEmpty,empty-archive,Rayonnages vides
library,bookStandEmpty,lectern,Lutrin vide
library,bookStand,open-grimoire,Grimoire sur lutrin
library,candleStandDouble,candelabrum,Candélabre
library,candleStand,candlestick,Chandelier sur pied
library,displayCaseBooks,manuscript-case,Vitrine de manuscrits
library,displayCaseOpen,open-display,Présentoir ouvert
library,displayCaseSword,sword-case,Vitrine d’armes
library,displayCase,empty-display,Vitrine vide
library,floorCarpetSmall,woven-rug,Tapis à motifs
library,floorCarpet,carpet-runner,Chemin de tapis
library,libraryChair,reading-chair,Chaise de lecture
library,longTableChairs,study-table,Table d’étude
library,longTableDecoratedChairsBooks,scholars-table,Table des érudits
library,longTableLarge,council-table,Table du conseil
library,longTable,trestle-table,Table sur tréteaux
library,wallBooks,archive-alcove,Alcôve de livres
farm,chimneyBase,hearth,Haut foyer en pierre
farm,chimneyTop,chimney,Cheminée
farm,cornDouble,cornfield,Champ de maïs
farm,cornYoungDouble,seedlings,Semis
farm,dirtFarmland,furrows,Sillons
farm,fenceHigh,paddock-fence,Barrière d’enclos
farm,fenceLowBroken,broken-fence,Clôture brisée
farm,fenceLow,pasture-fence,Clôture de pâture
farm,hayBalesStacked,haystack,Meule de foin
farm,hayBales,hay-bales,Bottes de foin
farm,hay,hay-bale,Botte de foin
farm,ladderStandBroken,broken-ladder,Échelle cassée
farm,ladderStand,leaning-ladder,Échelle inclinée
farm,ladderStraight,ladder,Échelle verticale
farm,planksCornerLeft,plank-corner,Angle de terrasse
farm,planksHighOld,worn-deck,Ponton usé
farm,planksHighSlope,ramp,Rampe de bois
farm,planksHigh,raised-deck,Terrasse sur pilotis
farm,planksHole,damaged-deck,Plancher percé
farm,planksOld,worn-decking,Plancher déformé
farm,planksSideVertical,plank-border,Bordure de planches
farm,planksSide,deck-edge,Rebord de terrasse
farm,roofCorner,hip-roof,Croupe de toiture
farm,roofInnerCorner,valley-roof,Noue de toiture
farm,roofSingleWall,gable-roof,Toit à pignon
farm,roofSingle,open-roof,Toit ouvert
farm,roof,roof-slope,Pan de toiture
farm,sacksCrate,grain-sacks,Sacs et caisse de grain
farm,sack,grain-sack,Sac de grain
farm,woodWallCross,cross-braced-wall,Mur à colombages croisés
farm,woodWallDiagional,braced-wall,Mur à écharpe
farm,woodWallDoorClosed,closed-barn-door,Porte de grange fermée
farm,woodWallDoorOpen,open-barn-door,Porte de grange ouverte
farm,woodWallDoorway,barn-doorway,Entrée de grange
farm,woodWallEmptyCross,cross-bracing,Croisillons de charpente
farm,woodWallEmptyDiagonal,diagonal-bracing,Contreventement
farm,woodWallEmptyOpen,timber-portal,Portique de bois
farm,woodWallGateClosed,closed-barn-gates,Portail de grange fermé
farm,woodWallGateOpen,open-barn-gates,Portail de grange ouvert
farm,woodWallGateway,barn-gateway,Porche de grange
farm,woodWallHoleCross,damaged-braces,Colombages ajourés
farm,woodWallHole,damaged-timber-wall,Cloison de bois percée
farm,woodWallRoofLeft,gable-end,Pignon de bois
farm,woodWallSupport,reinforced-wall,Paroi à renfort
farm,woodWallWindow,timber-window,Fenêtre de grange
farm,woodWall,timber-wall,Mur de planches
'@ | ConvertFrom-Csv
$files = [ordered]@{ dungeon = $Dungeon; library = $Library; farm = $Farm }
$expected = @{
    dungeon = '187A0888451317FE47CAAC5F26E984BB79C5DDCE9B8630926F0F5D9C0247D343'
    library = 'E8AC573B289E04D06AE2FEB174C526AEB6456C0655663CC4B3820942C8BD128F'
    farm = '6DD0DB7D26CB2999FD4A7A28E25B4727E61DAFAF1662CAC364EB97172A027268'
}
foreach ($pack in $files.Keys) {
    if ((Get-FileHash -LiteralPath $files[$pack] -Algorithm SHA256).Hash -ne $expected[$pack]) {
        throw "Unexpected $pack archive. Review the artwork and license before changing the approved digest."
    }
}
$assets = Join-Path $PSScriptRoot '../assets'
$stamps = Join-Path $assets 'stamps'
New-Item -ItemType Directory -Path $stamps -Force | Out-Null
$catalog = foreach ($pack in $files.Keys) {
    $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $files[$pack]).Path)
    try {
        [IO.Compression.ZipFileExtensions]::ExtractToFile(
            $zip.GetEntry('License.txt'), (Join-Path $assets "iso-$pack-license.txt"), $true)
        foreach ($row in $selection | Where-Object pack -EQ $pack) {
            $orientation = if ($row.entry -in 'stoneWallRound','stoneWallRoundBroken','roof','roofCorner','roofInnerCorner') { 'E' } else { 'S' }
            $source = $zip.GetEntry("Isometric/$($row.entry)_$orientation.png")
            $id = "iso-$($row.slug)"
            $file = Join-Path $stamps "$id.png"
            $stream = $source.Open()
            try {
                $sprite = [Drawing.Bitmap]::new($stream)
                try {
                    $format = [Drawing.Imaging.PixelFormat]::Format32bppArgb
                    $rect = [Drawing.Rectangle]::new(0,0,$sprite.Width,$sprite.Height)
                    $locked = $sprite.LockBits($rect, [Drawing.Imaging.ImageLockMode]::ReadOnly, $format)
                    try {
                        $bytes = [byte[]]::new($locked.Stride * $locked.Height)
                        [Runtime.InteropServices.Marshal]::Copy($locked.Scan0, $bytes, 0, $bytes.Length)
                        $box = [ZHAtlas.SpriteBounds]::Find($bytes, $sprite.Width, $sprite.Height, $locked.Stride)
                    } finally { $sprite.UnlockBits($locked) }
                    $tile = $sprite.Clone([Drawing.Rectangle]::new($box[0],$box[1],$box[2],$box[3]), $format)
                    try { $tile.Save($file, [Drawing.Imaging.ImageFormat]::Png) }
                    finally { $tile.Dispose() }
                } finally { $sprite.Dispose() }
            } finally { $stream.Dispose() }
            $name = $row.slug.Replace('-', ' ')
            [ordered]@{
                id = $id
                name = $name.Substring(0,1).ToUpperInvariant() + $name.Substring(1)
                nameFr = $row.fr
                path = "stamps/$id.png"
                category = $pack
                author = 'Kenney'
                source = "https://opengameart.org/content/isometric-miniature-$pack"
                sourceEntry = $source.FullName
                sourceBounds = $box
                license = 'CC0-1.0'
                redistributionAllowed = $true
                commercialUseAllowed = $true
                attributionRequired = $false
                collection = 'ZH Isometric Miniatures'
                width = $box[2]
                height = $box[3]
                sha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
            }
        }
    } finally { $zip.Dispose() }
}
if (($catalog.id | Sort-Object -Unique).Count -ne $catalog.Count -or
    ($catalog.sha256 | Sort-Object -Unique).Count -ne $catalog.Count) {
    $catalog | Group-Object sha256 | Where-Object Count -GT 1 | ForEach-Object { $_.Group.id }
    throw 'Duplicate id or PNG detected.'
}
ConvertTo-Json -InputObject $catalog -Depth 4 |
    Set-Content -LiteralPath (Join-Path $assets 'iso-catalog.json') -Encoding utf8NoBOM
Write-Output "Imported $($catalog.Count) distinct transparent PNGs."
