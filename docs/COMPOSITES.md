# Tampons composites

Un assemblage réunit plusieurs tampons en une image PNG transparente et réutilisable. Les objets d’origine restent sur la carte. Pour retravailler les pièces séparément, modifie ces originaux puis crée un nouvel assemblage.

## Créer un assemblage

1. Sur un même calque public et modifiable, sélectionne au moins deux tampons, par exemple un château, un bois et un village. Utilise Ctrl + clic pour compléter la sélection. Le bouton apparaît avec une sélection composée uniquement de tampons.
2. Choisis **Créer un tampon composite…**. Le damier indique la transparence. L’aperçu est réduit pour l’affichage.
3. Nomme la nouvelle ressource. Entre un pourcentage ou choisis une échelle rapide. À 200 %, un pixel de carte correspond à deux pixels dans le PNG. Les dimensions affichées incluent deux pixels de marge transparente de chaque côté.
4. Renseigne la collection, l’auteur et la licence. **Créer** enregistre l’image avec les imports privés du projet et active le nouvel outil de placement.
5. Clique pour placer une copie. Le contour et l’ombre supplémentaires sont désactivés au premier placement puisque les effets sont déjà intégrés. La **Fiche de la ressource** permet d’ajuster la largeur de placement, l’ancrage et les métadonnées.

Une image identique réutilise la ressource privée déjà présente, y compris son nom et sa fiche. Sa création est annulable tant qu’elle fait partie de l’historique d’édition. La taille de placement proposée suit la largeur de l’assemblage en unités de carte, avec les limites de la fiche de ressource de 1 à 1 000 px.

## Contenu, confidentialité et performances

- L’image conserve les proportions, la rotation, les symétries, les effets des tampons, l’ordre de superposition ou le tri vertical, l’opacité du calque et ses corrections colorimétriques. Elle respecte le cadre de la carte, les gommes, le masque du calque, l’écrêtage terrestre ou maritime et le brouillard. Les zones du brouillard sont supprimées.
- Le terrain, l’océan, la grille, le texte, les tampons hors sélection, les autres calques et les filtres de carte ne sont pas copiés. Les effets de fusion entre calques dépendent du fond et ne font pas partie du PNG. Une ressource aplatie ne contient plus de géométrie modifiable.
- Le moteur refuse notamment une sélection provenant d’un calque secret ou invisible, un tampon secret, un tampon lié à une entité cachée du joueur, une source introuvable ou une image entièrement transparente. Les droits de visibilité sont évalués à la création. Un changement ultérieur sur les originaux ne modifie pas les copies.
- L’aperçu et le rendu final utilisent un instantané du projet. L’encodage a lieu en arrière-plan et les commandes d’édition sont suspendues pendant le calcul. Réduis le pourcentage pour les très grands assemblages. Les contrôles des images privées s’appliquent, dont 16 384 px par dimension, 32 millions de pixels par image, 64 Mio par fichier et le budget cumulé du projet.
- Les tests `CompositeTests` contrôlent les pixels transparents, les superpositions, les restrictions de visibilité, les effets, les masques, l’écrêtage, la déduplication et la réouverture d’un pack.

## Réutiliser dans un autre projet

Dans la bibliothèque des tampons, ouvre la commande **.zhpack** et choisis la ressource à partager. Importe ensuite le pack dans le projet de destination. Pour transmettre uniquement l’assemblage, sélectionne sa fiche seule. Un pack plus large peut aussi contenir tes images sources privées. Vérifie les droits de chaque source et les crédits renseignés avant tout partage. La création du PNG ne modifie pas les droits de redistribution.

## English quick guide

Select two or more public stamps on one editable layer. Choose **Create composite stamp…**, check the transparent preview, enter a name, choose a resolution and supply credits. **Create** adds the flattened PNG to **Custom images** and selects it for placement. Source objects remain editable. Duplicate PNGs reuse their existing entry.

Only selected stamps and their local effects are included. Erasures, layer masks, terrain clipping and fog affect alpha. GM-only stamps, private layers and links to hidden world records are refused. Later changes to the visibility of the originals do not affect existing copies. Use **.zhpack** to transfer the individual resource, checking source licenses and credits before sharing.\n