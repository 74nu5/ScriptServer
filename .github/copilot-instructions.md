# Instructions Copilot pour HardlinkAnalyzer

<!-- Use this file to provide workspace-specific custom instructions to Copilot. For more details, visit https://code.visualstudio.com/docs/copilot/copilot-customization#_use-a-githubcopilotinstructionsmd-file -->

Ce projet est une application console C# qui analyse deux répertoires pour détecter les fichiers qui pourraient être liés par des hard links et génère un plan de correction.

## Contexte du projet
- **Langage** : C#
- **Type** : Application console .NET
- **Fonction** : Convertir un script bash d'analyse de hard links en C#

## Instructions spécifiques
- Utiliser des API .NET modernes pour les opérations sur les fichiers
- Implémenter une gestion d'erreurs robuste
- Utiliser des structures de données efficaces (Dictionary, HashSet)
- Prévoir une sortie console claire avec des emojis pour l'expérience utilisateur
- Gérer les chemins de fichiers de manière portable
- Utiliser SHA256 pour le calcul des checksums
- Optimiser les performances pour les gros répertoires

## Architecture recommandée
- Séparer la logique en classes distinctes
- Utiliser des méthodes asynchrones pour les opérations I/O intensives
- Implémenter une interface en ligne de commande claire
