# Registre des droits graphiques

Révision du 18 décembre 2026. Cette fiche décrit les décisions de distribution de ZH Atlas et les limites des vérifications. Les textes de licence des titulaires restent les références. Les droits des images sont documentés séparément de la licence du code.

## Identité visuelle de l’application

ZH Entertainment a fait créer la boussole avec OpenAI ImageGen pour ZH Atlas. La préversion locale comprend le logo horizontal, l’emblème carré et son adaptation ICO comme identité du logiciel. Leur provenance figure dans le [registre des sources](ASSET_SOURCES.md). Ils ne figurent dans aucun pack de carte. Aucune licence CC0, autorisation autonome de commercialiser la marque ni obligation d’attribution supplémentaire n’est déduite de la licence des tampons. Confirmer les conditions de réutilisation de l’identité avant publication.

## Biomes

Les huit préréglages combinent les matières internes et les illustrations du catalogue officiel. La correspondance entre familles et identifiants est déclarée dans BiomeMaterial.cs. Les auteurs, sources et licences restent ceux de l’inventaire de chaque fichier. Les vignettes, assemblages et variantes ne comptent pas comme de nouvelles ressources. Le val de Sylve est un projet de validation local, exclu des archives de distribution.

## Ponts

Les planches, joints, pierres, poutrelles, traverses et remous sont tracés localement par BridgeArtist à partir des courbes. Ces dessins procéduraux de ZH Atlas ne reposent sur aucun fichier graphique tiers. Leur source fait partie du code de rendu. Aucune variante de tablier n’est comptée dans le catalogue. Bellande, les îles de Verre et Valbrune sont des cartes locales de validation réalisées avec les dessins du catalogue et les tracés de ZH Atlas. Les viaducs entre îles sont procéduraux. Ces trois projets restent hors distribution.

## Cartes d’exemple

Les cartes de démonstration [Descordia](../samples/Descordia.zhatlas) et [Auriane](../samples/Auriane.zhatlas) sont générées localement à partir du catalogue fourni. Leurs lieux et relations sont fictifs. Les archives utilisent les identifiants publics et n’incorporent aucun import privé. Les conditions des illustrations ci-dessous restent applicables aux rendus. Le contrôle de distribution exige les deux exemples et refuse tout autre projet ou pack dans le ZIP.

## Contenu diffusé avec le logiciel

Les [1 000 ressources intégrées](ASSET_SOURCES.md) comprennent 214 tampons de Kenney, 768 tampons illustrés de ZH Entertainment et [18 textures procédurales](#textures-procédurales-officielles). **Plugins** répartit ces ressources entre [67 packs et 14 catégories](PLUGINS.md). Les 40 packs du filtre **Nouveautés** sont déjà inclus dans ce décompte.

| Ensemble | Origine et preuve | Redistribution | Utilisation commerciale | Crédit |
|---|---|---|---|---|
| ZH Ancient Parchment, sélection Kenney | [60 dessins](../assets/kenney-catalog.json) et [13 éléments d’itinéraires](../assets/routes-catalog.json), [notice de l’archive](../assets/kenney-license.txt), [fiche de l’auteur](https://opengameart.org/content/cartography-pack) | Oui, CC0-1.0 | Oui | Facultatif. Crédit recommandé « Kenney.nl » |
| ZH Isometric Miniatures · Donjon | Kenney, [66 dessins sélectionnés](https://opengameart.org/content/isometric-miniature-dungeon), [notice 2.3](../assets/iso-dungeon-license.txt) | Oui, CC0-1.0 | Oui | Facultatif. « Kenney.nl » |
| ZH Isometric Miniatures · Bibliothèque | Kenney, [29 dessins sélectionnés](https://opengameart.org/content/isometric-miniature-library), [notice 2.1](../assets/iso-library-license.txt) | Oui, CC0-1.0 | Oui | Facultatif. « Kenney.nl » |
| ZH Isometric Miniatures · Ferme | Kenney, [46 dessins sélectionnés](https://opengameart.org/content/isometric-miniature-farm), [notice 2.0](../assets/iso-farm-license.txt) | Oui, CC0-1.0 | Oui | Facultatif. « Kenney.nl » |
| 64 illustrations ZH Fantasy World, ZH Medieval Cities et ZH Dark Fantasy | [Provenance, prompts et inventaires par lot](ARTWORK.md). Création assistée par ImageGen. CC0-1.0 pour les droits disponibles sur les illustrations, à confirmer avec l’ensemble des licences avant publication | Oui | Oui | Facultatif |
| ZH Maritime · Ports et flottes | [16 dessins](../assets/zh-5.json) de ZH Entertainment avec l’outil intégré OpenAI ImageGen, [planche 5](ARTWORK.md#5) | Oui, CC0-1.0¹ | Oui¹ | Facultatif |
| ZH Fantasy Regional · Bastions des hautes terres | [16 dessins](../assets/zh-6.json) de ZH Entertainment avec l’outil intégré OpenAI ImageGen, [planche 6](ARTWORK.md#6) | Oui, CC0-1.0¹ | Oui¹ | Facultatif |
| ZH Dark Fantasy · Lieux maudits | [16 dessins](../assets/zh-7.json) de ZH Entertainment avec l’outil intégré OpenAI ImageGen, [planche 7](ARTWORK.md#7) | Oui, CC0-1.0¹ | Oui¹ | Facultatif |
| ZH Fantasy Regional · Terres sauvages | [16 dessins](../assets/zh-8.json) de ZH Entertainment avec l’outil intégré OpenAI ImageGen, [planche 8](ARTWORK.md#8) | Oui, CC0-1.0¹ | Oui¹ | Facultatif |
| Séries 9 à 18 · Civilisations, quartiers et villages | [160 dessins, consignes et inventaires](ART_09_18.md) de ZH Entertainment avec OpenAI ImageGen | Oui, CC0-1.0¹ | Oui¹ | Facultatif |
| Séries 19 à 28 · Merveilles et légendes | [160 dessins, consignes et inventaires](ART_19_28.md) de ZH Entertainment avec OpenAI ImageGen | Oui, CC0-1.0¹ | Oui¹ | Facultatif |
| Séries 29 à 38 · Paysages naturels | [160 dessins, consignes et inventaires](ART_29_38.md) de ZH Entertainment avec OpenAI ImageGen | Oui, CC0-1.0¹ | Oui¹ | Facultatif |
| Séries 39 à 48 · Transports, domaines et emblèmes | [160 dessins, consignes et inventaires](ART_39_48.md) de ZH Entertainment avec OpenAI ImageGen | Oui, CC0-1.0¹ | Oui¹ | Facultatif |

¹ Comme pour les quatre premières séries, ZH Atlas retient CC0-1.0 pour les droits disponibles sur ses illustrations. Confirmer ces conditions avec celles du reste de la distribution avant publication. Les séries 5 à 48 proviennent de consignes textuelles originales. Elles n’incorporent ni illustrations d’une bibliothèque commerciale ni fichiers privés. Le crédit facultatif des inventaires est « ZH Entertainment / OpenAI ImageGen ».

Les [141 fiches isométriques](../assets/iso-catalog.json) précisent pour chaque PNG la source, l’entrée d’archive, les marges retirées et les droits. Le [registre des sources](ASSET_SOURCES.md) décrit la sélection et les trois empreintes d’archive.

La [dédicace CC0](https://creativecommons.org/publicdomain/zero/1.0/) autorise la copie, la modification et la distribution, y compris commerciale, dans les limites de son [texte juridique](https://creativecommons.org/publicdomain/zero/1.0/legalcode). Les droits des tiers, notamment les marques et droits de la personnalité, restent à contrôler. La réutilisation n’implique aucune approbation de ZH Atlas par les auteurs.

## Collections consultées et décisions

| Produit étudié | Usages identifiés | Import local et redistribution par ZH |
|---|---|---|
| Inkarnate, neuf styles officiels du [tableau](PREMIUM_PACK_ANALYSIS.md), Dwarves 2.0 et mini-packs Holidays inclus | [Conditions générales](https://help.inkarnate.com/articles/7064072-terms-and-conditions) et [licence commerciale](https://help.inkarnate.com/articles/4991747-commercial-license). Les droits commerciaux concernent les cartes admissibles exportées pendant l’abonnement Studio. Les composants individuels restent protégés | Aucune extraction ou redistribution des images et textures, y compris celles de la sélection gratuite. Aucun importateur de bibliothèque Inkarnate |
| Inkarnate Marketplace, packs et compositions | La section Licenses des [conditions Marketplace](https://help.inkarnate.com/articles/4056577-marketplace-terms) rattache l’accès au compte. Les éventuelles options commerciales concernent les scènes ou exports admissibles | Aucun transfert des composants vers ZH Atlas ni mise à disposition comme pack |
| Wonderdraft Premium Pirates et Premium Fantasy Buildings | La [présentation commerciale](https://wonderdraft.net/) décrit des symboles libres de redevance. Elle ne confirme pas la redistribution des fichiers bruts ou leur exploitation dans un autre logiciel | Exclus de la distribution. Pour un fichier externe, vérifier le contrat fourni à l’acquéreur avant tout import |
| Forgotten Adventures Core Mapmaking Pack, Dungeon Decor 11 et extensions par biome | Le [résumé de l’auteur](https://www.forgotten-adventures.net/info/) distingue l’usage personnel des œuvres dérivées diffusées et exclut notamment l’intégration logicielle et la redistribution brute | Aucun fichier inclus. Vérifier le contrat complet applicable aux PNG/WebP acquis individuellement, conserver les projets privés |
| 2-Minute Tabletop, Grass & Road Assets 2 de Ross McConnell | La [fiche du pack de base](https://2minutetabletop.com/product/grass-road-assets-2/) indique [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/). Copie et adaptation non commerciales avec crédit, mention des changements et lien vers la licence. Les [précisions de l’auteur](https://2minutetabletop.com/faq/license-and-attribution/) distinguent les autres offres | Import personnel des images obtenues légalement dans ces limites. Exclusion du catalogue officiel afin de conserver un usage commercial ouvert. Aucune permission générale déduite pour la version premium |
| PeaPu, Cyberpunk City 01 | La [fiche](https://peapu.gumroad.com/l/PeaPuCyberpunkCity) différencie les fichiers pour Dungeondraft et l’accès aux PNG. Conditions de redistribution non confirmées | Exclu. Vérifier la licence jointe aux PNG avant emploi. Aucun décodage du format tiers |
| Autres pistes CC0 | [Liste des sources et réserves](ASSET_SOURCES.md) | Non intégrées. Vérifier la licence dans chaque archive et toute contribution tierce avant sélection |

## Contrat de métadonnées du catalogue officiel

Chaque dessin distribué possède un identifiant stable `id`, un nom `name`, un auteur `author`, une provenance `source`, une licence `license`, une collection `collection` et trois booléens `redistributionAllowed`, `commercialUseAllowed` et `attributionRequired`. Ajouter le chemin relatif `path`, le nom localisé `nameFr` et, si possible, `sourceEntry` et `sha256`. Si une attribution est nécessaire, fournir aussi la citation, l’URL de licence et la liste des transformations. Une valeur inconnue doit être clarifiée avant de publier un pack officiel.

## Packs à installer séparément

[Chemins à l’encre et Flèches tactiques](../optional-packs/README.md) utilisent les 13 mêmes fichiers Kenney sous CC0. Leur [inventaire](../optional-packs/catalog.json) associe chaque empreinte à son identifiant de pack et à sa source. Les PNG intégrés sont identiques aux originaux. Ces deux archives restent distinctes des distributions Windows. Ne pas compter leurs images deux fois.

## Imports privés

Les ressources ajoutées par l’utilisateur demeurent distinctes du catalogue public. Les archives de projet et les packs peuvent embarquer les images importées sous forme récupérable. **Partager un projet modifiable ou un pack revient à transmettre aussi les images qu’il contient.** Le fait qu’une ressource puisse servir dans un rendu personnel ne suffit pas à autoriser cette transmission. L’application ne vérifie pas les contrats en ligne.

Vérifier séparément le droit de copie locale, l’inclusion dans un projet partagé, la diffusion de la carte rendue et la revente éventuelle. Lorsque seule la carte finale peut être diffusée, utiliser un export aplati admis par la licence. Les images privées, sauvegardes et miniatures issues de campagnes ne doivent pas rejoindre les dépôts publics. Pour un export joueur, supprimer aussi les noms secrets des éléments publics et contrôler le rendu final.

## Textures procédurales officielles

ZH Entertainment met à disposition les **18 motifs graphiques** de [l’inventaire des textures](../assets/textures.json) sous [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). Leur copie, leur modification, leur redistribution et leur utilisation commerciale sont autorisées sans attribution obligatoire. Cette dédicace porte sur les motifs générés. Le [code du générateur](../src/ZHAtlas.Rendering/Pigments.cs) relève de la [licence du logiciel](../LICENSE.md). Utiliser une image privée comme texture ne modifie pas la licence de cette image.\n