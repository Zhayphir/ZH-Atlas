# Guide de ZH Atlas

**Paramètres → Apparence** propose Cabinet doré (sombre, par défaut) et Papier (clair). Sélectionne une vignette et clique sur **Valider**. Ce choix est enregistré sur le PC. Les couleurs de la carte et des exports restent indépendantes du thème.

[Régler les ponts, le fondu des villes et les lisières](WORKSHOP.md#ajuster-les-proportions-et-les-transitions). Les cartes antérieures gardent leur rendu tant que tu laisses leurs réglages d’origine.

**Tu peux vendre tes cartes**, y compris les commandes, les exports et les projets modifiables .zhatlas, grâce à [l’autorisation pour les cartes commerciales](../LICENSE.md#autorisation-complémentaire-pour-les-cartes-commerciales). ZH Atlas ne demande ni crédit sur les cartes ni redevance. Vérifie les droits des contenus importés, surtout les fichiers incorporés aux projets. Vendre le logiciel ou son code source exige une autorisation distincte.

[Découvrir l’atelier](WORKSHOP.md) · **Ctrl+K** recherche les commandes. **Outil** et **Calques** replient les panneaux séparément. Le nom du calque actif sous le titre de l’outil permet de changer de calque.

## Créer la première carte

Lance l’exécutable depuis le dossier décompressé. Sur l’accueil, **Nouveau projet** propose douze préréglages. Saisis d’abord la largeur, puis sélectionne un ratio pour calculer la hauteur. Tu peux encore modifier les deux dimensions entre 64 et 16 384 pixels. En mode vierge, commence sur une mer ou un sol selon le modèle. Les modèles correspondent à des dimensions, des textures de fond et des grilles.

Pour un monde généré, choisis **Générer un monde**. Conserve la graine et les paramètres pour retrouver la composition. Les quantités demandées guident le générateur en fonction de l’espace disponible. Chaque élément appartient à un calque modifiable. L’option **Érosion thermique** adoucit le relief avant de produire les terres. Laisse-la à zéro pour conserver le calcul initial. Les cartes d’exemple **Descordia** et **Auriane** s’ouvrent en copie depuis l’accueil.

## Dessiner

1. Avec **Terres** (M), maintiens le clic gauche et glisse. **Océan** (X) enlève de la terre. Pour une grande île, choisis **Contour**, clique les sommets et valide avec Entrée. Le seau remplit la zone connexe sous le curseur. Le contour irrégulier et le littoral se règlent séparément.
2. Active **Peinture** (B) et garde **[Texture du sol](TEXTURE_ORDER.md)**. Choisis la matière, l’opacité, le bord doux et le fondu naturel. **Appliquer au sol peint** met aussi à jour les peintures à bord doux du calque actif. Peins sur terre ou sur l’eau. La gomme retire cette matière sur le calque actif. Les objets et le littoral restent intacts. Sur une ancienne carte, sélectionne le calque contenant les peintures puis **Intégrer les peintures au sol**. **Ctrl+Z** annule l’opération. Pour effacer une côte, utilise Océan.
3. Ajoute un calque à droite pour les objets. Avec **Tampons** (O), sélectionne un dessin et clique pour le placer. En placement massif, glisse le pinceau. Ctrl + clic dans la galerie mélange les variantes. Règle densité, rayon, espacement et variation. Le tri vertical convient aux reliefs et forêts.
4. Pose des sommets avec **Route** (R), **Rivière** (I), **Territoires** (F ou G) ou **Tracé** (L). Termine par Entrée, double-clic ou clic droit. Retour arrière supprime le dernier sommet. Échap abandonne le geste.
5. Avec **Texte** (T), règle la police Windows et clique à l’emplacement voulu. Le dialogue accepte plusieurs lignes. Avec Sélection, double-clique pour changer le texte. L’outil Lumière (K) ajoute un halo coloré.
6. Dans **Carte → Réglages de la carte**, règle la terre et le fond, la maille, la couleur hexadécimale, l’unité, la grille et l’aspect général. **Mesure** (U) affiche la longueur de la ligne ouverte et l’aire du polygone refermé. L’aimant s’active dans la barre inférieure.

**Affiner les détails au zoom** est activé par défaut dans les paramètres. L’image de navigation s’affiche immédiatement. Lorsque tu cesses de bouger, le moteur redessine les textes et les contours dans la zone visible. Désactive cette option si tu préfères limiter la mémoire utilisée.

Dans **Territoires** (F), choisis **Frontière et territoire**. Pars du bord de l’île, trace sur terre et clique en mer pour former une province. Tu peux aussi fermer une boucle intérieure. Avec **Route** (R), essaie **Voie ferrée** ou **Chaussée pavée**. Pour modifier une route, sélectionne-la avec V puis choisis **Style du tracé**. Déplace la frontière avec **V** pour ajuster les territoires liés en une seule opération. Avec **G**, place trois points près du littoral puis appuie sur Entrée pour prendre toute l’île. Ajoute un sommet à l’intérieur pour une portion de côte. Les ponts se créent aux croisements avec les rivières de l’outil **I**. Le [Carnet des voies](VOIES.md) explique les raccords et les textures.

**Pour recolorer une voie ou une rivière**, active son calque. Avec **V**, clique sur le tracé puis sur **Couleur et tracé…**. Tu peux aussi le retrouver dans **Modifier un tracé** avec **R** pour les routes et les voies ferrées, **I** pour les rivières ou **L** pour les tracés libres, même à 0 % d’opacité. L’épaisseur, l’opacité, la couleur et l’échelle des motifs texturés se règlent sur la carte. Décoche **Aperçu en direct** pour revoir l’original. **Échap** annule les retouches et **Appliquer** les valide en une fois. **Ctrl+Z** les annule en une fois.

**Pour réutiliser la couleur d’une route sur un nom de ville**, enregistre-la dans **Ma palette** puis choisis **Texte → Palette…**. Clique sur la pastille puis sur **Valider**. Les champs couleur de la peinture unie, des lumières, de la grille et des territoires datés utilisent aussi ce nuancier.

**Pour changer l’aspect d’une province**, ouvre **Remplissage et frontière** après le dernier clic, ou sélectionne la zone ou son trait avec **V**. Les onglets **Territoire** et **Frontière** ont leurs propres couleurs et opacités. Les réglages apparaissent directement sur la carte. Décoche **Aperçu en direct** pour comparer à l’original. La molette zoome et le glisser déplace la vue. Une ligne commune change pour tous les côtés. **Appliquer** enregistre les retouches ensemble et **Ctrl+Z** les annule en une fois. Pour retrouver une zone transparente, active son calque et ouvre **F → Modifier un tracé**. Les réglages de **Nouveau tracé** concernent uniquement la prochaine création.

**Pour enregistrer une couleur**, règle la teinte sur la bande arc-en-ciel, puis la saturation et la luminosité dans le rectangle. Clique sur **Ma palette → + Enregistrer**. Clique sur une pastille pour la réutiliser, puis sur la corbeille pour l’enlever de la palette. Les couleurs conservées sur ce PC restent disponibles sur tes autres cartes, y compris après **Annuler** ou **Échap**. Le [Carnet des voies](VOIES.md) détaille les raccourcis et le fonctionnement du nuancier.

**Pour retirer un tampon**, active son calque puis utilise **Sélection (V)** ou **Tampons (O)**. Fais un clic droit sur le dessin, vérifie son nom et choisis **Supprimer ce tampon**. La commande cible ce seul tampon. Avec V tu peux aussi sélectionner plusieurs objets et appuyer sur **Suppr**. **Ctrl+Z** restaure les objets. Vérifie les cadenas du calque et du tampon si la commande est grisée.

**Pour relier deux îles**, choisis **R → Voie ferrée → Ponts entre îles**. Avec un trait continu et un calque réglé sur **Partout**, clique à terre sur chaque île. Le second clic termine le viaduc. **Pour diviser une province**, sélectionne le territoire avec **V → Diviser le territoire** puis relie deux points du contour doré.

## Biomes et placement

Appuie sur **C**, sélectionne une matière et peins sur la terre. Les touches consécutives proches de la même définition se rejoignent. La gomme retire les textures et biomes du calque actif sans toucher au décor. Utilise un calque séparé pour gommer les seuls biomes. **Maj + clic** retrouve une matière. Pour un ancien projet, **Intégrer les biomes au sol** convertit aussi les anciennes peintures du calque. Enregistre une copie. **Nouveau**, **Modifier** et **Variante** ouvrent l’éditeur. Avec **V**, le surlignage du terrain indique le geste qui sera déplacé. Avec **O**, ajuste la position avant de relâcher. Le [guide de l’atelier](WORKSHOP.md) détaille ces gestes et les 16 modes de fusion.

## Organiser

Le panneau droit va du premier plan à l’arrière-plan. Glisse une ligne pour la réordonner. Survole un mode de **Fusion** pour l’essayer. **Options** affiche les réglages et masques. Clique sur le nom d’un calque pour l’activer. Les pictogrammes adjacents masquent ou verrouillent le calque. La fusion vers le bas concerne les calques compatibles avec une fusion conservant leur aspect. Sépare le terrain, la peinture, les objets et les noms pour faciliter les retouches.

**Sélection** (V) cible uniquement le calque actif. Clique un objet ou glisse sur un espace vide pour encadrer des points. Ctrl ajoute à la sélection. Le lasso se coche dans le panneau. Déplace un tracé sélectionné en prenant le trait entre ses sommets. Glisse un nœud pour l’ajuster, double-clique sur un segment pour en ajouter un, Alt + clic sur un nœud pour le retirer.

| Geste | Action |
|---|---|
| Molette, clic milieu, espace + glisser | Zoom centré sur le curseur et navigation |
| Ctrl + 0, Ctrl + 1 | Ajustement, échelle 100 % |
| Maj + molette, W ou S | Taille ou redimensionnement |
| Ctrl + molette, H ou J | Rotation, symétrie horizontale ou verticale |
| Ctrl + C, X, V, D, Suppr | Copier, couper, coller, dupliquer, supprimer |
| Ctrl + G, Ctrl + Maj + G | Grouper et dissocier |
| Ctrl + Z, Ctrl + Y | Annuler et rétablir |
| Ctrl + N, O, S, Maj + S, P | Créer, ouvrir, enregistrer, enregistrer sous, exporter |
| Ctrl+K, F6, Maj+F6 | Recherche, partie suivante ou précédente de l’éditeur |
| Ctrl+Maj+I, Ctrl+Maj+L | Panneau de l’outil, panneau des calques |
| Tab, F11, F1 | Concentration, plein écran, aide |

Dans Paramètres, change la langue ou les touches des outils. Les lettres W, S, H et J restent réservées. Si un champ de texte a le focus, clique sur la carte avant de reprendre les raccourcis.

## Outils avancés

- Avec **Peinture**, Alt + clic relève la couleur affichée et **Motif…** oriente le placement du motif indépendamment du diamètre. Maj + clic liste les matières présentes avant gomme, effacement par masque ou effets. **Mes pinceaux** permet de nommer, ajouter, choisir et retirer des réglages du projet. Valide le dialogue pour conserver les changements. La pression agit sur le diamètre à main levée avec un stylet compatible.
- **Objets** retrouve une forme masquée par un autre dessin. Filtre par catégorie ou mot, puis sélectionne un ou plusieurs objets. Un dossier regroupe des calques sans modifier l’ordre de dessin. Filtre le panneau par dossier pour le renommer, le verrouiller ou le masquer en bloc.
- **Masquer** (D) réduit l’opacité du contenu du calque, **Révéler** (A) la rétablit. La désactivation et l’inversion du masque conservent les traits. Le terrain est partagé. Pour limiter les objets à la terre ou à la mer, change l’écrêtage du calque. **Réglages** agit sur sa couleur et son aperçu.
- Active les poignées de Bézier dans la sélection. Les poignées mauves modifient la tangente de chaque côté. Le [profil de largeur](VARIABLE_WIDTH.md) donne du débit à une rivière. Pour suivre une route avec des symboles, choisis le tampon, sélectionne ensuite la route et utilise **Répéter un tampon**. Le groupe créé reste indépendant du tracé.
- Pour écrire sur un chemin, sélectionne-le et choisis la commande de texte. Le libellé suit une copie de la géométrie. Voir la [typographie](TYPOGRAPHY.md). **Dimensions** règle [l’échelle ou le cadre](RESIZE.md). La miniature indique la zone visible en zoom.

## Images privées et packs

Pour retrouver les 640 derniers dessins, choisis **Plugins → Source → Nouveautés**. Le bouton **[Plugins](PLUGINS.md)** sur l’accueil et dans l’éditeur gère les packs disponibles pour toutes les cartes de ce PC. Choisis une **Catégorie**, puis clique sur **Actif** ou **Inactif**. **Tout activer** et **Tout désactiver** s’appliquent aux résultats visibles et aux pages suivantes du même filtre. Sélectionne un dessin dans la fenêtre Plugins ouverte depuis l’éditeur pour le poser. Les cartes conservent les images déjà utilisées.

Depuis **Tampons**, **Importer** accepte PNG, JPEG, WebP, un [sous-ensemble SVG](SVG.md) et .zhpack. Tu peux aussi déposer plusieurs fichiers dans la fenêtre. Les données sont incorporées au projet et les images identiques sont dédupliquées par empreinte. Dans la fiche d’un import, saisis sa licence, son auteur et sa collection. Les mots-clés sont recherchables. L’outil de peinture propose également les images du projet comme motifs répétés.

Le bouton **↑ .zhpack** ouvre la sélection des fichiers privés. Vérifie le nombre d’images cochées, même après avoir changé le filtre. **Ajouter les résultats** coche toutes les images filtrées et **Vider** réinitialise le choix. Un pack contient les originaux et leurs métadonnées. Vérifie les droits de diffusion. Pour regrouper plusieurs tampons, sélectionne-les puis utilise [Créer un tampon composite](COMPOSITES.md).

## Campagne et confidentialité

**Univers** ouvre les fiches triables par date, type ou nom. L’outil N propose huit vues thématiques, une chronologie et la gestion des relations. Pour une frontière datée ou un brouillard, dessine un territoire, sélectionne-le et utilise **Associer à l’univers**. **Repères des fiches** affiche les noms dans l’éditeur. Pour découvrir ce module, génère un monde avec les fiches de royaumes activées et passe en vue politique. Voir le [guide de campagne](WORLD.md).

**Un .zhatlas, sa miniature ou une sauvegarde peuvent révéler toute la campagne.** Pour partager, coche la vue joueur dans Exporter, actualise l’aperçu et vérifie l’image finale. Marque explicitement les secrets. Un simple objet opaque posé par-dessus un élément privé ne remplace pas cette précaution. Privilégie un PNG unique pour les joueurs. Les ZIP par calques séparent les objets visibles et peuvent rendre visibles des éléments cachés par d’autres calques.

## Sauvegarder, récupérer et exporter

Ctrl + S écrit un fichier local v2. Une carte v1 est mise à niveau lors de l’enregistrement. Utilise Ctrl + Maj + S pour la laisser intacte. **Versions locales**, l’icône en forme d’horloge, conserve des copies nommées dans un dossier voisin du projet terminé par `.versions`. Ouvre un instantané pour reprendre sur une copie. Si tu renommes ou déplaces le fichier, ce dossier reste à son emplacement précédent. Une nouvelle sauvegarde conserve la version précédente sous .zhatlas.bak. Le dialogue Ouvrir peut aussi ouvrir cette copie. Les dossiers et favoris de l’accueil sont virtuels. Renommer un projet depuis l’accueil renomme le fichier local.

Sur l’accueil, **Auriane · 4 royaumes** ouvre une copie politique prête à modifier.

Les préférences et les récupérations de sessions interrompues résident dans `%LOCALAPPDATA%\ZH Entertainment\ZH Atlas`. La récupération par défaut intervient au bout de trois minutes de session si le projet a changé. Après une interruption, sélectionne la date proposée sur l’accueil puis enregistre la copie récupérée. Une fermeture normale avec abandon volontaire retire la récupération de cette session.

Ctrl + P propose la carte complète, le calque actif, la sélection ou la zone visible. Les préréglages donnent une largeur en pixels et conservent le ratio. Utilise PNG ou TIFF pour les grands formats. Le fichier ZIP de tuiles contient les positions des fragments dans leurs noms et un index JSON. L’export des calques les montre individuellement sur le terrain commun. Les détails de formats figurent dans [EXPORT.md](EXPORT.md). La précision du fond de terrain reste limitée à environ 8,4 Mpx. Prévois assez d’espace libre pour le fichier temporaire.\n

[Mises à jour automatiques de l’édition installée](UPDATES.md) · Le ZIP portable reste manuel.
