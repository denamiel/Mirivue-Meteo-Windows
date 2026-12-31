# Mirivue Météo pour Windows 11

[← Accueil Mirivue Météo](https://github.com/denamiel/Mirivue-Meteo) · [KDE Plasma](https://github.com/denamiel/Meteo-KDE) · [English](#english)

Un widget météo de bureau autonome, sobre et configurable, conçu pour Windows 11. Données de MET Norway (met.no), sans compte dans l’application.

- Conditions actuelles, prévisions quotidiennes et horaires, pression, humidité et vent.
- Durée du jour, lever et coucher du soleil ; décimales au choix.
- Fond standard, transparent ou verre dépoli réglable ; fenêtre outil, sans entrée dans Alt+Tab.
- Recherche mondiale en ligne à la demande (Open-Meteo / GeoNames), ou hors ligne dans 308 278 lieux : villes, communes et quartiers (France, outre-mer et monde), coordonnées manuelles ou localisation ponctuelle avec autorisation.
- Interface française et anglaise, démarrage avec Windows sur demande.

## Installation

La version 0.1.6 est actuellement distribuée **en test privé et gratuitement** via le [Microsoft Store](https://apps.microsoft.com/detail/restricted/9N2ZGF58G5LD) ; seuls les comptes autorisés peuvent l’installer. Le code source est public, mais la distribution Store n’est pas encore ouverte à tous. Le Store signe le paquet et fournit les mises à jour.

Après installation : clic droit sur le widget pour accéder aux réglages et à l’aide. Pour le lancement automatique : Paramètres Windows → Applications → Démarrage → Mirivue Météo. Si une ancienne version portable est installée, quitte-la et désactive son raccourci de démarrage avant de lancer celle du Store.

## Catalogue commun

Le fichier de 308 278 lieux du MSIX 0.1.6 (dont 50 663 quartiers et autres localités) est conservé comme catalogue hors ligne Windows, issu du catalogue KDE historique. Le mode en ligne de la version 0.1.7 partage le fournisseur du plasmoïde KDE Store (Open-Meteo / GeoNames). La CI assemble les dix segments du [catalogue canonique KDE](https://github.com/denamiel/Meteo-KDE/tree/c015412eac734507e6363677f1c3df45fe4bf0c7/location-data/world) et contrôle SHA-256 `350a1f5bae71a849ecabbdaee7358ba2b0d4478071ccd0a84b3165795a2991f4`. La recherche hors ligne n’effectue aucune requête réseau. La recherche en ligne est facultative, sans compte ni télémétrie, à la demande, avec limite locale et cache. `windows/generate-places.py` reste l’outil de préparation d’un futur instantané, à qualifier et épingler ensemble pour les deux éditions.

## Développement

Application WPF / .NET 10, Windows 11 x64. La CI assemble le catalogue commun épinglé avec KDE et génère les icônes, exécute les tests et vérifie l'installation du MSIX de développement sur un runner Windows. Les paquets de développement ne sont pas destinés à l'installation utilisateur ; aucune soumission au Store n’est automatique.

- [Documentation de qualification MSIX](windows/msix/README.md)
- [Politique de confidentialité / Privacy policy](windows/msix/PRIVACY.md)
- [Signaler un problème](https://github.com/denamiel/Mirivue-Meteo-Windows/issues) (sans publier de données personnelles)

Code sous [licence MIT](LICENSE). Icônes et météo : [MET Norway](https://www.met.no/en); catalogue : [GeoNames](https://www.geonames.org/) (CC BY 4.0) et [API Géo](https://geo.api.gouv.fr/) (Licence Ouverte 2.0). Recherche en ligne : [Open-Meteo Geocoding](https://open-meteo.com/en/docs/geocoding-api), GeoNames CC BY 4.0, usage non commercial sans publicité ni promotion. Les licences des données et icônes sont conservées.

Le code initial de ce dépôt est issu de la [version qualifiée 0.1.6](https://github.com/denamiel/Meteo-KDE/tree/b86ad372fd77208bf1303b851e8b0caa818703eb/windows), dont l’historique est conservé dans le dépôt d’origine. La version installée et son identité Microsoft Store restent inchangées.

## English

Mirivue Météo is a configurable desktop weather widget for Windows 11 (x64), with MET Norway forecasts, sunrise/sunset and daylight duration, optional frosted glass, online (Open-Meteo) or offline place search, optional one-time location permission and French/English UI.

The source is public (MIT); the [Microsoft Store release](https://apps.microsoft.com/detail/restricted/9N2ZGF58G5LD) is currently free and restricted to private testers. To enable launch at sign-in, open Windows Settings → Apps → Startup → Mirivue Météo. See the [privacy policy](windows/msix/PRIVACY.md) and [MSIX developer guide](windows/msix/README.md).
