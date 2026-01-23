# HardlinkAnalyzer

Une application console C# optimisée qui analyse deux répertoires pour détecter les fichiers qui pourraient être liés par des hard links, génère un plan de correction, applique les corrections automatiquement, et **identifie les fichiers uniques**.

## Description

Cette application est la conversion C# d'un script bash qui :
1. **Analyse** : Compare deux répertoires (A et B) et identifie les fichiers qui pourraient être liés
2. **Planifie** : Génère un plan de correction dans `hardlink_fix_plan.txt`
3. **Applique** : Crée automatiquement les hard links selon le plan
4. **Vérifie** : Permet de vérifier si deux fichiers sont liés par hard link
5. **🆕 Unique** : Identifie les fichiers présents uniquement dans A ou B

## Utilisation

### 🔍 Analyser et générer un plan
```bash
dotnet run -- analyze "/chemin/vers/A" "/chemin/vers/B"
# ou mode optimisé pour gros fichiers (>100MB)
dotnet run -- analyze-fast "/chemin/vers/A" "/chemin/vers/B"
```

### 🔍 Identifier les fichiers uniques (🆕 Nouveauté !)
```bash
dotnet run -- unique "/chemin/vers/A" "/chemin/vers/B"
# Génère un rapport détaillé dans unique_files_report.txt
```

### 📁 Créer des hard links pour fichiers uniques (🆕 Nouveauté !)
```bash
# Simulation (recommandé en premier)
dotnet run -- copy-unique "/chemin/vers/A" "/chemin/vers/B" --dry-run

# Création de hard links avec confirmation
dotnet run -- copy-unique "/chemin/vers/A" "/chemin/vers/B"

# Création automatique (sans confirmation)
dotnet run -- copy-unique "/chemin/vers/A" "/chemin/vers/B" --yes
```

### 🔧 Appliquer le plan de correction
```bash
dotnet run -- apply
# ou
HardlinkAnalyzer.exe apply
```

### ✅ Vérifier si deux fichiers sont liés
```bash
dotnet run -- verify "/chemin/fichier1" "/chemin/fichier2"
# ou
HardlinkAnalyzer.exe verify "/chemin/fichier1" "/chemin/fichier2"
```

### 📖 Mode legacy (rétrocompatibilité)
```bash
dotnet run -- "/chemin/vers/A" "/chemin/vers/B"
# ou
HardlinkAnalyzer.exe "/chemin/vers/A" "/chemin/vers/B"
```

## Fonctionnalités

- ✅ **Analyse récursive** des répertoires
- ✅ **Calcul des checksums SHA256** pour identifier les fichiers identiques
- ✅ **Gestion des inodes réels** sur Unix/Linux via syscall `stat()`
- ✅ **Fallback avec approximation** sur Windows et en cas d'échec Unix
- ✅ **Génération automatique** d'un plan de correction (`hardlink_fix_plan.txt`)
- ✅ **Application automatique** des corrections de hard links
- ✅ **Vérification de liens** entre deux fichiers spécifiques
- ✅ **🆕 Analyse des fichiers uniques** entre répertoires A et B
- ✅ **🆕 Création de hard links pour fichiers uniques** avec conservation de l'arborescence et synchronisation automatique
- ✅ **🆕 Mode simulation (--dry-run)** pour valider les opérations avant exécution
- ✅ **🆕 Confirmation automatique (--yes)** pour l'automatisation
- ✅ **Interface utilisateur** avec emojis et progression
- ✅ **Gestion d'erreurs robuste** avec fallbacks appropriés
- ✅ **Architecture modulaire** et maintenable
- ✅ **Compatibilité cross-platform** (Windows, Linux, macOS)

## 🆕 Création de hard links pour fichiers uniques

La nouvelle fonctionnalité permet de créer des hard links pour les fichiers uniques du répertoire A vers le répertoire B en conservant parfaitement l'arborescence des dossiers. **Contrairement à une copie**, les hard links économisent l'espace disque et maintiennent une synchronisation automatique.

### Caractéristiques principales

- � **Hard links intelligents** : Crée des liens durs au lieu de copies
- 💾 **Économie d'espace** : 0 octet d'espace disque utilisé (pas de duplication)
- 🔄 **Synchronisation automatique** : Les modifications se propagent instantanément
- �📁 **Conservation de l'arborescence** : Reproduit la structure complète des dossiers
- 🛡️ **Mode simulation** : Teste la création sans modifier les fichiers (`--dry-run`)
- ⚡ **Confirmation intelligente** : Affiche un plan détaillé avant la création
- 📊 **Progression détaillée** : Suivi en temps réel du processus
- ⚠️ **Détection des conflits** : Signale les fichiers qui seraient écrasés
- 🚀 **Mode automatique** : Confirmation automatique pour l'automatisation (`--yes`)
- 🌍 **Cross-platform** : Fonctionne sur Windows (CreateHardLinkW) et Linux/Unix (link syscall)

### Exemples d'utilisation

```bash
# 1. Simulation pour voir ce qui serait lié
dotnet run -- copy-unique "/source/A" "/dest/B" --dry-run

# 2. Création interactive (demande confirmation)
dotnet run -- copy-unique "/source/A" "/dest/B"

# 3. Création automatique pour scripts
dotnet run -- copy-unique "/source/A" "/dest/B" --yes
```

### Avantages des hard links vs copie

| Aspect | Hard Links | Copie traditionnelle |
|--------|------------|---------------------|
| **Espace disque** | 0 octet supplémentaire | Double l'espace utilisé |
| **Synchronisation** | Automatique et instantanée | Manuelle ou par script |
| **Performance** | Création quasi-instantanée | Limitée par I/O disque |
| **Cohérence** | Garantie (même inode) | Risque de désynchronisation |
| **Maintenance** | Une seule version | Multiples copies à maintenir |

### Sécurités intégrées

- ✅ Vérification de l'existence des répertoires source et destination
- ✅ Analyse préalable pour détecter les fichiers uniques
- ✅ Plan de création détaillé avec tailles et chemins
- ✅ Détection et signalement des écrasements potentiels
- ✅ Création automatique des répertoires manquants
- ✅ Support cross-platform (Windows + Linux/Unix)
- ✅ Gestion robuste des erreurs avec rapports détaillés

## Architecture

- `Program.cs` : Point d'entrée et gestion des commandes
- `HardlinkAnalyzer.cs` : Logique principale d'analyse
- `HardlinkCorrector.cs` : Application des corrections de hard links
- `FileHelper.cs` : Utilitaires pour les opérations sur les fichiers
- `UniqueFilesAnalyzer.cs` : 🆕 Analyse et copie des fichiers uniques
- `OptimizedHardlinkAnalyzer.cs` : 🆕 Analyseur optimisé pour gros fichiers
- `FileHashCache.cs` : 🆕 Cache persistant des hashes avec optimisations

## Workflow complet

### 1. Analyse initiale
```bash
# Créer des répertoires de test
mkdir test_A test_B

# Ajouter des fichiers de test
echo "contenu identique" > test_A/fichier1.txt
echo "contenu identique" > test_B/fichier1.txt
echo "contenu différent A" > test_A/fichier2.txt
echo "contenu différent B" > test_B/fichier2.txt

# Analyser les répertoires
dotnet run -- analyze test_A test_B
```

### 2. Application des corrections
```bash
# Appliquer le plan de correction
dotnet run -- apply
```

### 3. Vérification des résultats
```bash
# Vérifier que les hard links ont été créés
dotnet run -- verify test_A/fichier1.txt test_B/fichier1.txt
```

## Format du plan de correction

Le fichier `hardlink_fix_plan.txt` contient :
```
/chemin/vers/B/fichier1 /chemin/vers/A/fichier1
/chemin/vers/B/fichier2 /chemin/vers/A/fichier2
...
```

Chaque ligne indique qu'un hard link peut être créé : `[source] [destination]`

## Prérequis

- .NET 9.0 ou supérieur

## Compilation

```bash
dotnet build
```

## Notes techniques

- **🐧 Unix/Linux** : Utilise une approximation sécurisée basée sur les métadonnées (P/Invoke désactivé pour éviter les segfaults)
- **🪟 Windows** : Utilise les APIs Windows `CreateHardLink()` pour la création de liens et approximation pour la détection
- **🔄 Fallback robuste** : Gestion d'erreurs complète avec continuité du traitement même en cas d'erreurs sur des fichiers individuels
- **⚡ Performance optimisée** : Pré-calcul des checksums et cache des hashes pour éviter les recalculs
- **📈 Scalabilité** : Feedback de progression pour les gros répertoires
- **🔒 Sécurité** : Protection contre les segmentation faults et validation des chemins
