# ZH Atlas · 0.5.12-preview.1

[English](#english) · [Fonctionnalités](FEATURE_MATRIX.md) · [Feuille de route](ROADMAP.md)

Cette préversion Windows 11 x64 contient un guide bilingue et deux cartes modifiables, Descordia et Auriane. Le catalogue compte 1 000 ressources dans 67 packs. Les packs facultatifs reprennent treize illustrations déjà comptées. Les projets personnels doivent rester hors du dépôt.

## Apparence

**Paramètres → Apparence** propose Cabinet doré (sombre, par défaut) et Papier (clair). Sélectionne une vignette et clique sur **Valider**. Ce choix est enregistré sur le PC. Les couleurs de la carte et des exports restent indépendantes du thème.

Le parcours WPF --workspace vérifie la sélection exclusive, l’annulation, la sérialisation des préférences et la conservation du cadrage, des pixels, de l’outil actif et de l’historique. Les anciennes préférences utilisent Cabinet doré.

## Vérifications locales de la 0.5.11-preview.2

Le 18 décembre 2026, les 846 tests .NET ont réussi. Sept exécutions de la version extraite ont couvert l’interface, les packs, les couleurs et la réouverture des cartes. Les images exportées des deux cartes de test sont restées identiques après réouverture. Le contrôle isolé de l’installateur a conservé le projet témoin à la désinstallation. Les associations de fichiers et les raccourcis restent à tester sur un profil Windows neuf.

| Objets | Déplacement p95 | Relâchement p95 | Relâchement à composition WPF, médiane | Pic mémoire |
| ---: | ---: | ---: | ---: | ---: |
| 10 000 | 0,16 ms | 33,75 ms | 16,08 ms | 357 Mio |
| 100 000 | 0,17 ms | 9,09 ms | 22,77 ms | 441 Mio |

Ces deux essais locaux mesurent les gestionnaires et la composition WPF. La fréquence réelle des images à l’écran reste à mesurer. Voir le [protocole](DEVELOPMENT.md).

## English

**Settings → Appearance** offers Gilded cabinet (dark, default) and Paper (light). Pick a preview and click **Apply**. The choice is saved on this PC. Map and export colors are independent of the interface.

Windows 11 x64 preview with two editable maps and 1,000 resources in 67 packs. The optional packs repeat thirteen catalog illustrations. The local Release build passed 846 tests and seven checks of the extracted portable application. The table reports object count, p95 move and release handler times, median release-to-WPF-composition latency and peak memory. These measurements do not establish display frame rates.

The isolated installer test preserved a sample project after uninstall. File associations and shortcuts still need a clean Windows profile. Review the [license](../LICENSE.md) and [asset records](ASSET_LICENSES.md) before public distribution. See [build and test instructions](DEVELOPMENT.md).\n
