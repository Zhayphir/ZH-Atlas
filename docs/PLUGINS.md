# Plugins graphiques

Depuis l’accueil ou la barre supérieure de l’éditeur, ouvre **Plugins**. Les **67 packs intégrés** sont actifs au départ. Leurs 14 catégories regroupent 982 tampons et 18 textures, soit **1 000 ressources** utilisables hors connexion. Une sélection faite ici vaut pour les cartes ouvertes avec le même profil Windows. Tu peux aussi lancer `ZHAtlas.exe --plugins`.

![Aperçu du gestionnaire de packs graphiques](plugins.png)

## Nouveautés

Choisis **Source → Nouveautés** pour parcourir **40 packs de seize dessins**, soit 640 nouveaux tampons. Pour retrouver le pack **Cimes alpines**, sélectionne aussi **Paysages** dans **Catégorie** puis saisis `cimes`. Pour composer un réseau ferroviaire, efface la recherche et passe à **Trains et industrie**. Tu peux activer **Gares et dépôts** indépendamment de **Trains à vapeur**.

Les notices illustrent le contenu des quatre groupes de nouveautés. Consulte les inventaires des [villes et civilisations](ART_09_18.md), des [merveilles et légendes](ART_19_28.md), des [paysages naturels](ART_29_38.md) et des [transports, domaines et emblèmes](ART_39_48.md).

## Activer une catégorie

1. Efface les filtres avec **×** puis choisis **Inclus** dans **Source** et **Paysages** dans **Catégorie**. La liste contient treize packs.
2. Clique sur **Tout désactiver**. Les treize packs disparaissent des choix de tampons. Les montagnes et les arbres déjà placés restent sur tes cartes.
3. Choisis **Inactifs** dans **État** puis saisis `forets`. Clique sur **Inactif** en face de **Reliefs et forêts**. Le pack se réactive et disparaît de cette liste d’inactifs.
4. Le bouton **×** efface les filtres. Il conserve les choix d’activation. Pour rétablir tous les packs, efface les filtres puis clique sur **Tout activer**.

La recherche couvre les noms des packs, les catégories, les collections fournies et les titres des images. Elle accepte les mots sans accents. Les crédits et les mots-clés des images privées sont aussi pris en compte. Les filtres se combinent. L’activation groupée agit sur tous les résultats du filtre, y compris ceux qui restent à afficher.

## Les 14 catégories intégrées

| Catégorie | Packs | Noms dans l’interface française |
|---|---:|---|
| Paysages | 13 | Reliefs et forêts · Contrées enchantées · Nature à l’encre · Cimes alpines · Curiosités géologiques · Arbres feuillus · Massifs forestiers · Fleuves et lacs · Marais et tourbières · Déserts et savanes · Terres polaires · Littoraux sauvages · Îles et archipels |
| Villes et forts | 7 | Cités et monuments · Quartiers médiévaux · Villages et repères à l’encre · Fortifications à l’encre · Bastions des hautes terres · Rues des guildes · Quartier royal |
| Civilisations | 4 | Royaumes du Nil · Cités égéennes · Cités de la soie · Provinces des shoguns |
| Villages | 3 | Hameaux alpins · Villages du delta · Domaines agricoles |
| Exploration | 3 | Voyages et créatures · Navigation et symboles à l’encre · Ports et flottes |
| Sites et biomes | 4 | Lieux maudits · Terres sauvages · Merveilles du monde · Frontières sauvages |
| Merveilles et légendes | 10 | Bastions de la nuit · Terres maudites · Refuges féeriques · Flore enchantée · Savants des astres · Passages magiques · Domaines impériaux · Vestiges de la faille · Escales d’aventure · Bestiaire des confins |
| Itinéraires | 2 | Chemins à l’encre · Flèches tactiques |
| Routes et rivières | 3 | Ponts et passages · Relais de voyage · Vie fluviale |
| Trains et industrie | 4 | Gares et dépôts · Trains à vapeur · Mines et forges · Ports des nuages |
| Héraldique | 2 | Bannières des maisons · Insignes du pouvoir |
| Constructions | 4 | Sols, ponts et escaliers · Murailles et portes · Granges et charpentes · Champs et clôtures |
| Intérieurs | 2 | Taverne et réserves · Bibliothèque et archives |
| Textures | 6 | Sols et biomes · Mers et rivières · Volcan et lave · Bois et pavés · Sol de donjon · Parchemin |

## Utiliser un pack

Sur l’accueil, la partie droite présente les dessins du pack. Depuis l’éditeur, clique sur le nom d’un pack actif puis sur une vignette. L’outil Tampons ou Peinture s’ouvre avec la ressource choisie. Pour une image personnelle, choisis d’abord son utilisation comme tampon ou texture.

La désactivation filtre les palettes et conserve les objets déjà posés, les projets et leur rendu. Les fonds actuels restent disponibles dans les paramètres de la carte. Les démonstrations et le générateur conservent leurs propres choix de ressources. Les dessins déjà intégrés à un projet restent dans le fichier. Une même image proposée par plusieurs packs personnels reste accessible si au moins un de ces packs est actif.

## Ajouter ses propres fichiers

- **Installer des .zhpack** accepte plusieurs archives ZH Atlas. Chaque archive devient un pack personnel. Si les mêmes images sont réinstallées, le nom, la catégorie et le choix d’activation sont conservés.
- **Créer avec des images** réunit les PNG, JPEG, WebP et [SVG acceptés](SVG.md) dans un pack. Donne-lui un nom et une catégorie libre ou choisis une catégorie existante. Tu peux aussi déposer les fichiers dans la fenêtre Plugins.
- **Source → Personnels** permet de retrouver les packs ajoutés. **Modifier** change le nom et la catégorie. **Désinstaller** demande confirmation et conserve les fichiers d’origine et les copies des projets. Une image que le projet conserve peut donc réapparaître dans ses imports après désinstallation.
- Dans l’éditeur, choisir une image personnelle ajoute sa copie au projet. Cette action peut être annulée. Ouvrir le gestionnaire et explorer les vignettes ne modifie rien dans la carte. **Tampons → Importer** ajoute directement au seul projet. **↑ .zhpack** sert à exporter une sélection autorisée.

Les packs sont des données graphiques locales. Aucune extension exécutable, connexion à un compte ou récupération automatique depuis un site. [L’achat sur Inkarnate](INKARNATE_PACKS.md) ne fournit pas une autorisation d’extraire des images pour un autre éditeur. Vérifie les [droits de tes fichiers](ASSET_LICENSES.md) avant de partager une carte modifiable ou un pack.

## Stockage et dépannage

Les préférences sont dans `%LOCALAPPDATA%\ZH Entertainment\ZH Atlas\Plugins\disabled.json`. Les index et les images privées résident dans le sous-dossier `Packs`. Les projets n’ont pas besoin de ce dossier pour réafficher une image incorporée. Une autre instance recharge les préférences à l’ouverture de Plugins.

En cas d’anomalie signalée, clique sur **Anomalies** pour lire le fichier en cause. Conserve les originaux. Réinstaller une collection depuis ses fichiers source permet de récupérer une image manquante. Si le fichier de préférences est endommagé, ferme les instances, mets ce fichier de côté et rouvre Plugins. Les packs reprennent alors leur état actif par défaut. Les projets restent inchangés.\n