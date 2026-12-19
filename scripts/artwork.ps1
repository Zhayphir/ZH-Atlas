param([string]$Sheet,[ValidateRange(1,8)][int]$Series=1)
$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Drawing
$assets=Join-Path $PSScriptRoot '../assets'
$null=New-Item -ItemType Directory -Force -Path "$assets/stamps"
if ($Sheet) {
    $atlas=[Drawing.Bitmap]::FromFile((Resolve-Path $Sheet).Path)
    $side=$atlas.Width
    Write-Output "$side x $($atlas.Height)"
    $rows=@(0,310,614,937,1254)
    $cols=@(@(0,312,625,944,1254),@(0,301,625,939,1254),@(0,312,626,946,1254),@(0,307,628,936,1254))
    $ids='peak ridge hills volcano fir oak forest palm village city castle ruin ship bridge compass dragon'.Split()
    $labels='Pic enneigé|Crêtes|Collines|Volcan|Sapins|Chêne|Forêt|Palmiers|Village|Cité|Château|Ruines|Galion|Pont|Rose des vents|Dragon'.Split('|')
    if ($Series -eq 2) {
        $rows=@(0,313,627,940,1254)
        $cols=@($rows,$rows,$rows,$rows)
        $ids='lighthouse port obelisk mill temple fort cathedral tower cave stones pyramid mushrooms kraken longship islet airship'.Split()
        $labels='Phare|Port|Obélisque|Moulin|Temple|Fort|Cathédrale|Tour|Grotte|Cromlech|Pyramide|Champignons|Kraken|Drakkar|Îlot|Dirigeable'.Split('|')
    }
    $collection="ZH Fantasy World"
    if ($Series -eq 3) {
        $rows=@(0,310,609,936,1254)
        $cols=@(@(0,310,625,939,1254),@(0,310,625,939,1254),@(0,310,625,939,1254),@(0,310,625,939,1254))
        $ids='cottage merchant stable manor smithy library tavern market townhall chapel gatehouse keep barn watermill fountain abandoned'.Split()
        $labels='Chaumière|Maison de marchand|Écuries|Manoir|Forge|Bibliothèque|Auberge|Marché|Hôtel de ville|Chapelle|Porte fortifiée|Donjon rond|Grange|Moulin à eau|Fontaine|Maison abandonnée'.Split('|')
        $collection="ZH Medieval Cities"
    }
    if ($Series -eq 4) {
        $rows=@(0,308,625,935,1254)
        $cols=@(@(0,310,622,943,1254),@(0,310,625,939,1254),@(0,304,626,937,1254),@(0,310,624,940,1254))
        $ids='worldtree arch deadwood witchhut icefort citadel monastery amethyst winterwood autumnwood mesa glacier basalt skyisle dunes titan'.Split()
        $labels='Arbre-monde|Arc effondré|Bois mort|Antre de sorcière|Fort des glaces|Citadelle de lave|Monastère|Améthystes|Sapins enneigés|Forêt automnale|Mesa|Glacier|Basalte|Île suspendue|Dunes|Heaume de titan'.Split('|')
        $collection="ZH Dark Fantasy"
    }
    if ($Series -eq 5) {
        $rows=@(0,314,615,935,1254)
        $cols=@(@(0,314,635,944,1254),@(0,309,631,936,1254),@(0,309,627,936,1254),@(0,322,616,963,1254))
        $ids='cog galley junk dhow skiff barge catamaran shipwreck customs-house boatshed quay-crane fish-market shipyard jetty harbor-chain beacon-brazier'.Split()
        $labels='Nef marchande|Galère à rames|Jonque aux voiles rouges|Boutre à voile latine|Barque de pêche|Péniche de fret|Catamaran à voile|Épave sur les récifs|Douane sur pilotis|Hangar à bateaux|Grue à roue du quai|Halle aux poissons|Chantier naval|Ponton en T|Chaîne du port|Brasier du port'.Split('|')
        $english='Merchant cog|Oared galley|Red-sailed junk|Lateen dhow|Fishing skiff|Cargo barge|Sailing catamaran|Shipwreck on the reef|Customs house on stilts|Boat shed|Quayside treadwheel crane|Fish market|Shipyard|T-shaped jetty|Harbor chain|Harbor brazier'.Split('|')
        $collection="ZH Maritime"
        $category="fleet"
    }
    if ($Series -eq 6) {
        $rows=@(0,310,627,937,1254)
        $cols=@(@(0,316,625,944,1254),@(0,303,611,932,1254),@(0,311,629,936,1254),@(0,309,628,934,1254))
        $ids='ring-citadel palace-fort star-fort mountain-gate timber-watch signal-tower guardhouse granary skybridge mountain-pass peak-trail fallen-keep covered-wall drawbridge trebuchet battering-ram'.Split()
        $labels='Citadelle à enceintes concentriques|Palais fortifié|Fort en étoile|Porte des profondeurs|Mirador en bois|Tour à feu|Corps de garde|Grenier fortifié|Pont des cimes|Col fortifié|Sentier des crêtes|Forteresse éboulée|Rempart à hourds|Barbacane à pont-levis|Trébuchet à contrepoids|Bélier couvert'.Split('|')
        $english='Concentric citadel|Fortified palace|Star fort|Mountain gate|Timber lookout|Signal tower|Round guardhouse|Fortified granary|Skybridge|Fortified mountain pass|Summit trail|Collapsed fortress|Wall with timber hoarding|Drawbridge barbican|Counterweight trebuchet|Covered battering ram'.Split('|')
        $collection="ZH Fantasy Regional"
        $category="bastions"
    }
    if ($Series -eq 7) {
        $rows=@(0,313,624,937,1254)
        $cols=@(@(0,316,618,942,1254),@(0,315,615,941,1254),@(0,309,629,938,1254),@(0,311,629,925,1254))
        $ids='crimson-rift void-stones barrow bone-portal necropolis roadside-shrine fallen-queen thorn-cloister ghost-willow giant-ribs chained-spire broken-aqueduct gibbet haunted-mine flame-hand dragon-eggs'.Split()
        $labels="Faille écarlate|Monolithes du néant|Tertre funéraire|Portail d’ossements|Nécropole|Sanctuaire du chemin|Reine déchue|Cloître des épines|Saule spectral|Côtes de géant|Aiguille enchaînée|Aqueduc brisé|Gibet à cage|Mine hantée|Main de la flamme bleue|Œufs de dragon".Split('|')
        $english='Crimson rift|Void monoliths|Burial mound|Bone portal|Necropolis|Roadside shrine|Fallen queen|Thorn cloister|Ghost willow|Giant rib bones|Chained spire|Broken aqueduct|Gibbet cage|Haunted mine|Hand of the blue flame|Dragon eggs'.Split('|')
        $collection="ZH Dark Fantasy"
        $category="cursed-sites"
    }
    if ($Series -eq 8) {
        $rows=@(0,322,629,942,1254)
        $cols=@(@(0,317,625,933,1254),@(0,309,623,919,1254),@(0,313,622,933,1254),@(0,314,617,930,1254))
        $ids='waterfall hot-springs ravine cenote redwoods mangroves birches cherry-grove sandstone-arch karst alpine-valley coastal-bluff oasis acacias heather-moor ice-cave'.Split()
        $labels='Cascade à paliers|Sources chaudes|Gorges boisées|Cénote|Séquoias géants|Mangrove|Bouleaux dorés|Cerisiers en fleurs|Arche de grès|Pics karstiques|Vallée alpine|Falaise côtière|Oasis|Acacias de savane|Lande de bruyère|Grotte de glace'.Split('|')
        $english='Tiered waterfall|Hot springs|Wooded ravine|Cenote|Giant redwoods|Mangroves|Golden birches|Cherry blossom grove|Sandstone arch|Karst pinnacles|Alpine valley|Coastal bluff|Desert oasis|Savanna acacias|Heather moor|Ice cave'.Split('|')
        $collection="ZH Fantasy Regional"
        $category="biomes"
    }
    if ($Series -ge 5) {
        $sourceSha256=(Get-FileHash -LiteralPath $Sheet -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    $items=foreach($i in 0..15) {
        $r=[math]::Floor($i/4)
        $c=$i%4
        $x=[int]($cols[$r][$c]*$side/1254)
        $y=[int]($rows[$r]*$atlas.Height/1254)
        $w=[int]($cols[$r][$c+1]*$side/1254)-$x
        $h=[int]($rows[$r+1]*$atlas.Height/1254)-$y
        $stamp=$atlas.Clone([Drawing.Rectangle]::new($x,$y,$w,$h),[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $id="zh-"+$ids[$i]
        $stamp.Save("$assets/stamps/$id.png",[Drawing.Imaging.ImageFormat]::Png)
        $stamp.Dispose()
        $entry=[ordered]@{id=$id;name=$ids[$i];nameFr=$labels[$i];author="ZH Entertainment / OpenAI ImageGen";source="docs/ARTWORK.md#$Series";collection=$collection;license="CC0-1.0";redistributionAllowed=$true;commercialUseAllowed=$true;attributionRequired=$false;path="stamps/$id.png"}
        if ($Series -ge 5) {
            $entry.name=$english[$i]
            $entry.category=$category
            $entry.sourceSha256=$sourceSha256
            $entry.sourceBounds=@($x,$y,$w,$h)
            $entry.width=$w
            $entry.height=$h
            $entry.sha256=(Get-FileHash -LiteralPath "$assets/stamps/$id.png" -Algorithm SHA256).Hash.ToLowerInvariant()
        }
        $entry
    }
    $items | ConvertTo-Json | Set-Content "$assets/zh-$Series.json" -Encoding utf8
    $atlas.Dispose()
}
# The application's branding is built separately by build-icon.ps1.
