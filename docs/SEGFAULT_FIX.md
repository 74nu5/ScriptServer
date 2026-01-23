# Note sur la correction du segmentation fault

## Problème identifié
Le segmentation fault était causé par l'implémentation P/Invoke des fonctions système Unix `stat()` et `__xstat()`. Les problèmes potentiels incluaient :

1. **Structure incompatible** : La structure `UnixStat` peut ne pas correspondre exactement à la structure native sur toutes les distributions Linux
2. **Versions de libc différentes** : Les signatures des fonctions peuvent varier selon les systèmes
3. **Alignement mémoire** : Problèmes d'alignement des structures lors des appels P/Invoke

## Solution appliquée
Désactivation temporaire des P/Invoke et utilisation de l'approximation sécurisée basée sur les métadonnées des fichiers.

## Optimisations ajoutées
1. **Pré-calcul des hashes** : Évite de recalculer les checksums des fichiers B à chaque comparaison
2. **Feedback de progression** : Affichage du progrès pour les gros répertoires
3. **Gestion d'erreurs robuste** : Continue le traitement même en cas d'erreurs sur des fichiers individuels

## Prochaines améliorations possibles
- Implémentation P/Invoke plus robuste avec détection automatique de l'architecture
- Support pour différentes versions de libc
- Cache persistant des checksums pour les très gros répertoires
