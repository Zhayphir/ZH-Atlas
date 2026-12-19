# Feuille de route de la bibliothèque

Le comptage réel repose sur les inventaires JSON livrés, après contrôle des doublons. Une archive de projet privée n’entre jamais dans ce total.

Le [catalogue](ASSET_SOURCES.md) atteint **1 000 ressources** dans [67 packs et 14 catégories](PLUGINS.md). Aux 342 tampons et 18 textures déjà disponibles s’ajoutent 640 tampons répartis en 40 nouveaux packs. Le total comprend 982 tampons et 18 textures. Les [archives de transfert](../optional-packs/README.md) reprennent 13 dessins de Kenney déjà intégrés.

Les [séries 9 à 18](ART_09_18.md) étendent les civilisations, les villes et les villages. Les [séries 19 à 28](ART_19_28.md) couvrent les merveilles et les légendes. Les [séries 29 à 38](ART_29_38.md) apportent des reliefs, des forêts, des fleuves et des littoraux. Les [séries 39 à 48](ART_39_48.md) ajoutent des transports, des domaines agricoles, des sites industriels et des emblèmes.

Le volume prévu pour 0.5 est atteint. Il reste à éprouver la cohérence d’échelle des collections dans trois scènes complètes, une ville, une rencontre extérieure et un intérieur. Ces essais artistiques restent distincts des [contrôles de découpe](ARTWORK.md#découpe-et-contrôle) des fichiers.

## Volumes cumulés visés

| Version | Dessins ou textures distincts | Critère de sortie artistique |
|---|---:|---|
| 0.3 | 250 | Créer un monde lisible avec reliefs, forêts, villes, fortifications, ports et ornements dans une même perspective |
| 0.5 | 1 000 | Réaliser aussi une ville modulaire, une rencontre extérieure et un intérieur, sans rupture d’échelle |
| 0.8 | 3 000 | Vérifier les raccords entre packs, les ancrages, les séries de variantes et les scènes nocturnes |
| 1.0 | 5 000 | Disposer de scènes de référence pour toutes les collections, d’identifiants pérennes et de notices complètes |
| Long terme | 25 000 et plus | Étendre en priorité les lacunes signalées dans les scénarios réels |

Un nouveau format, une résolution supérieure, une rotation, une simple recoloration, le miroir, la miniature ou la planche composée de dessins déjà comptés valent **zéro dessin supplémentaire**. Une variante compte si sa géométrie, son geste ou sa fonction graphique diffère sensiblement. Une série procédurale se compte par motif conçu, jamais par graine.

## Collections et suites proposées

| Collection | Sujets à développer ou à compléter | Épreuve de validation |
|---|---|---|
| ZH Fantasy World | Cimes, collines, bouquets d’arbres, bourgs, tours, capitales | Monde en miniature avec repères distincts |
| ZH Fantasy Regional | Les reliefs, biomes, fleuves et domaines agricoles sont intégrés. Compléter les vergers et les haies | Traverser une vallée sans répétition de silhouette évidente |
| ZH Medieval Cities | Relier les rues des guildes au quartier royal par des cours et passages modulaires | Construire un îlot avec entrée et cour accessibles |
| ZH Historical Empires | Compléter les quatre civilisations imaginaires par des quartiers portuaires et des zones rurales | Distinguer les quatre architectures au même niveau de zoom |
| ZH Enchanted Realms | Associer refuges et flore enchantée à des clairières raccordables | Conserver des entrées visibles sous la végétation |
| ZH Arcanum | Décliner les accès aux observatoires et aux passages magiques | Identifier une paire de passages sur deux cartes |
| ZH Adventure | Développer les abords des escales et les traces de créatures | Relier un itinéraire aux rencontres du bestiaire |
| ZH Isometric Miniatures | Compléter les angles et transitions entre dalles, charpentes et mobilier | Raccorder deux pièces en gardant l’échelle de la dalle de référence |
| ZH Watercolor | Lavis transparents, frondaisons, tuiles et clôtures | Superposer deux lavis en conservant le trait |
| ZH Ancient Parchment | Symboles à l’encre, hachures, légendes, papier | Imprimer une carte monochrome sans perte de repère |
| ZH Fantasy Battlemaps | Sols, pierres, campements et accessoires | Vérifier l’emprise de chaque obstacle sur une grille |
| ZH Dungeon | Murs, angles, jonctions, dalles, escaliers, pièges | Assembler un couloir fermé sans jour au raccord |
| ZH Dark Fantasy | Nécropole, ruines, bois morts et sanctuaires intégrés. Compléter les cryptes | Lecture des portes et chemins à faible luminosité |
| ZH Political Maps | Les bannières et insignes sont intégrés. Compléter les sièges, limites et trames | Départager deux pays sans recourir uniquement à la couleur |
| ZH Maritime | Les navires, ports, littoraux et archipels sont intégrés. Ajouter des tronçons de rivage raccordables | Identifier les voies navigables près de la côte |
| ZH Modern Warfare | Infrastructures, ouvrages de franchissement, symboles de fiction | Conserver les distinctions à petite échelle |
| ZH Science Fiction | Sas, cloisons, conduites, machines, signaux | Permuter un module sans déplacer son raccord |
| ZH Steampunk | Relier les gares, dépôts, mines et ports aériens par des voies et canalisations modulaires | Construire un quartier industriel avec un jeu de matériaux réduit |
| ZH Descordia | Les domaines impériaux et vestiges de la faille sont des propositions visuelles | Distinguer le contenu de démonstration des éléments d’univers validés par l’auteur |

### Prochain lot proposé

Composer un rivage continu à partir des littoraux de la série 37 et des équipements portuaires de la série 5. Repérer les raccords manquants, puis créer les seules pièces nécessaires à l’enchaînement de la falaise, de la crique et du débarcadère. Vérifier les silhouettes sur fonds sombre et clair, le pied du relief et le sens des ombres.

## Distribution visée

1. Garder le moteur, les importateurs, les exemples redistribuables et le catalogue minimal dans **ZH-Atlas**. Les licences et le contenu embarqué doivent rester disponibles sans réseau.
2. Préparer **ZH-Atlas-Assets** pour les sources, inventaires et collections supplémentaires. Distinguer les originaux de travail des fichiers de diffusion. Regrouper les images par collection, chaque lot avec sa notice de licence et sa version.
3. Prévoir un manifeste de pack officiel contenant la version minimale du logiciel, les identifiants et droits par fichier, et des empreintes SHA-256 vérifiables. Les packs privés contenant uniquement des noms et des images n’apportent aucune preuve de licence.
4. Tester le chargement depuis un fichier local, y compris depuis une clé USB et sur une installation sans réseau. Refuser les chemins dangereux, contenus non reconnus, incohérences de taille, décompressions excessives et collisions d’identifiants. Conserver un catalogue exploitable après erreur.
5. Après autorisation explicite de publication, proposer les mêmes fichiers gratuitement dans GitHub Releases. Une éventuelle récupération depuis l’application devra rester volontaire et présenter provenance, taille et licence avant installation. Aucune mise à jour silencieuse de ressources déjà utilisées.

La séparation physique en deux dépôts et la récupération de collections en ligne restent à réaliser. Ce plan n’autorise aucune publication.

## Contrôles avant intégration

- Examiner la licence de l’archive et de chaque apport externe, puis remplir le [contrat de métadonnées](ASSET_LICENSES.md).
- Vérifier les dimensions décodées, l’alpha, le cadrage, l’absence de bord clair et les ancrages. Signaler les doublons binaires et comparer les silhouettes voisines sur une planche de contrôle.
- Regarder les ressources à 32, 96 et 256 pixels sur deux fonds. Tester les textures en mosaïque 3 × 3 avec et sans rotation.
- Rejouer les cartes de démonstration après modification du catalogue. Vérifier qu’un ancien dessin ne soit jamais remplacé implicitement par un autre.
- Contrôler les archives générées pour exclure fichiers de travail, projets privés et ressources dépourvues d’autorisation de redistribution.\n