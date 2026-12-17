# PrévoyanceCH

Application **Blazor WebAssembly (.NET 10) PWA** portable sur **iPhone** et **macOS** pour modéliser la prévoyance retraite en Suisse.

## Fonctionnalités

- **Modélisation des besoins à la retraite** : budget mensuel détaillé par postes (logement, LAMal, alimentation, mobilité, loisirs, imprévus) ou taux de remplacement, inflation composée et modulation par phases de vie (*Go-Go / Slow-Go / No-Go*).
- **Arbitrage Rente vs Capital vs Mix (0 % à 100 %)** :
  - Curseur interactif en temps réel et calcul automatique du **mix optimal** selon votre objectif (patrimoine net maximal, charge fiscale minimale, ou couverture des charges fixes par les rentes garanties).
  - Modélisation complète de la **fiscalité suisse** :
    - **Impôt unique sur le retrait en capital** (IFD au 1/5 LIFD art. 38 + barème cantonal/communal + **échelonnement sur 1 à 5 années fiscales**).
    - **Impôt annuel sur le revenu** (IFD progressif 2025/2026 + ICC avec quotient familial/splitting, rentes imposées à 100 %, dividendes/intérêts imposables vs **plus-values privées exonérées en Suisse**).
    - **Impôt annuel sur la fortune** (franchises célibataire/marié, tranches progressives en ‰, **bouclier fiscal** VD/GE).
- **Paramètres complets de la caisse de pension (2e pilier / LPP)** :
  - Presets réglementaires (Entreprise Split, Minimum légal LPP, Caisse cadre enveloppante, Droit public CPEV/CPEG/PUBLICA, Plan 1e).
  - Avoirs obligatoire et surobligatoire, salaire brut, déduction de coordination, bonifications par tranche d'âge, taux d'intérêt, taux de conversion enveloppant ou séparé, pénalité anticipation / majoration ajournement, plafond de retrait en capital, rachats LPP avec alerte légale de blocage 3 ans.
  - **1er pilier (AVS)** (barèmes 2025/2026, plafond couple 150 %, **13e rente AVS**) et **3e pilier A** (comptes multiples).
- **Paramètres du lieu de résidence (13 communes/cantons précalibrés + édition libre)** :
  - Coefficients cantonal et communal, impôt ecclésiastique, splitting, méthode cantonale d'imposition du capital, tranches fortune et bouclier fiscal.
  - **Comparateur intercantonal** instantané sur votre scénario exact.
- **Fortune privée, Immobilier & Autres revenus** :
  - Liquidités, portefeuille titres/ETF, immobilier (valeur fiscale, hypothèque, valeur locative avec simulation d'abolition, amortissement depuis le capital), revenus locatifs, activité accessoire, prévoyance du conjoint.
- **100 % privé & hors ligne** : sauvegarde locale (`localStorage`), multi-scénarios, export CSV et export/import JSON.

## Lancer localement sur macOS

```bash
dotnet run
```

Puis ouvrir `http://localhost:5280` dans Safari ou Chrome.

## Installation sur iPhone et macOS (PWA sans compte Apple Developer)

1. Publier le dépôt sur GitHub (`https://github.com/ARB1204/PrevoyanceCH`) et activer **GitHub Pages** (*Source: GitHub Actions* — le workflow `.github/workflows/deploy-gh-pages.yml` est déjà configuré).
2. **Sur iPhone** : ouvrir l'URL dans Safari → **Partager** → **Sur l'écran d'accueil**.
3. **Sur macOS** : ouvrir l'URL dans Safari → **Fichier** → **Ajouter au Dock** (ou installer la PWA depuis Chrome/Edge).

## Avertissement

Cet outil propose une modélisation financière et fiscale indicative basée sur les mécanismes suisses 2025/2026 et ne remplace pas un conseil fiscal ou actuariel personnalisé.

---

© 2026 Arnaud B. — Distribué sous **Licence GNU GPL-3.0** (voir [LICENSE](LICENSE)).
