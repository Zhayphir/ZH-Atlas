# Mises à jour Windows · 0.5.13-preview.1

Depuis une version antérieure, fermer ZH Atlas et lancer une fois le nouvel installateur. Ensuite, la version installée consulte le flux public GitHub Releases à chaque démarrage normal. Si une version plus récente est disponible, elle télécharge automatiquement le programme d’installation complet et vérifie sa signature de mise à jour. Fermer normalement toutes les fenêtres et laisser l’installation se terminer avant de relancer. Aucun choix de mise à jour ni redémarrage forcé. Le ZIP portable reste hors ligne et se remplace manuellement.

Aucune carte ni préférence envoyée. GitHub reçoit les données de connexion habituelles et la version de l’application. L’éditeur fonctionne aussi sans réseau. Une coupure pendant le téléchargement reporte l’essai au démarrage suivant. Le diagnostic local se trouve dans %LOCALAPPDATA%\ZH Entertainment\ZH Atlas\Updates\status.txt. Une installation Windows interrompue pendant la copie peut nécessiter de relancer le setup manuellement.

## Publication

1. Avec PowerShell 7, lancer ./scripts/release-local.ps1. Contrôler les fichiers et le commit de construction.
2. Sur le poste de signature uniquement, lancer ./scripts/sign-update.ps1. La clé privée CNG ZHAtlas.UpdateSigning.v1 reste dans le profil Windows. Prévoir une sauvegarde protégée avant changement de poste. Une perte de clé sans sauvegarde exige une nouvelle installation manuelle. Ne jamais remplacer la clé publique sans stratégie de transition.
3. Joindre update.txt, ZHAtlas-Setup-win-x64.exe, ZHAtlas-Portable-win-x64.zip et SHA256SUMS.txt à la même release vX.Y.Z ou vX.Y.Z-preview.N. Vérifier les quatre pièces avant publication. Ne pas remplacer une version déjà distribuée. Les brouillons sont ignorés. Les préversions acceptent les préversions et les versions stables plus récentes. Les versions stables ignorent les préversions.
4. Vérifier depuis une installation précédente sur un profil de test. La signature ECDSA P-256 lie la version, la cible Windows x64 et le SHA-256 de l’installateur. Elle est distincte de la signature Authenticode de Windows.
