# Préparation Microsoft Store — Mirivue Météo

Le format MSIX garde la fenêtre WPF et son moteur ; aucune installation ni modification de la version portable. La variante Store cible Windows 11 x64 et requiert seulement le réseau pour MET Norway et l'exécution bureau normale (capacité `runFullTrust`, sans élévation). Le démarrage natif est déclaré désactivé : l'utilisateur choisit de l'activer dans Paramètres > Applications > Démarrage après installation.

La première ouverture importe, si accessible, les préférences du widget portable sans modifier l'original. Les paramètres du Store sont ensuite conservés dans LocalState. Quitter et désactiver l'ancien raccourci de démarrage avant de lancer la version Store pour éviter les doubles instances. Pas de suppression automatique de l'ancienne version.

## Qualification et publication séparées

- La CI utilise une identité fictive et un certificat de développement éphémère, uniquement sur le runner Windows jetable. Ce paquet n'est pas destiné à un poste utilisateur.
- Pour fabriquer un paquet de soumission, utiliser l'identité exacte de l'application réservée dans Partner Center : Name, Publisher et PublisherDisplayName. La version MSIX a quatre composantes ; la dernière vaut zéro. Ne jamais réutiliser l'identité fictive pour le Store.
- Microsoft signe le paquet après certification. Choisir la diffusion privée (groupe du compte Microsoft du testeur), prix gratuit, Windows 11. Le compte développeur et l'acceptation des conditions doivent être validés par le propriétaire.
- Prévoir une fiche en français, les captures du widget, la politique de confidentialité hébergée avec une URL HTTPS stable, et justifier `runFullTrust` : application WPF de bureau classique avec fenêtre outil, icône de notification, accès en lecture au papier peint et prévisions HTTPS ; pas de service ni d'élévation.
- Tester l'installation du paquet sur Windows, puis vérifier les exigences de certification avant soumission. La validation de CI n'est pas la certification Microsoft.

## Version 0.1.5 : localisation et langue

- Une seule application : français ou anglais selon la langue d'affichage de Windows, choix manuel possible. Le système métrique est conservé.
- Premier démarrage sans lieu imposé ; la recherche de ville utilise l'index GeoNames cities500 embarqué, transformé et comprimé lors de la construction. Données GeoNames sous CC BY 4.0 : https://www.geonames.org/ ; source https://download.geonames.org/export/dump/ ; empreinte de l'archive consignée dans la CI.
- Le bouton « Me localiser » requiert une action explicite et demande l'autorisation Windows. La position approximative proposée n'est utilisée pour MET Norway qu'après enregistrement. Refus ou échec : recherche locale et coordonnées manuelles restent accessibles. Aucune surveillance en arrière-plan.
- La recherche propose l'altitude facultative et le fuseau horaire IANA du lieu. Les coordonnées manuelles utilisent le fuseau du système.
- « Aide… » depuis le menu contextuel, la zone de notification et les réglages explique le démarrage automatique natif.
- Tests matériels nécessaires : consentement/refus de localisation réelle sur Windows 11 ; aucun test simulé n'est une preuve de fonctionnement de la géolocalisation physique.
- Avant nouvelle soumission privée : fiche française et anglaise, politique de confidentialité mise à jour, capability location expliquée, prix gratuit et audience privée inchangés. Publication publique séparée.

## Version 0.1.6 : communes françaises

- Le catalogue officiel API Géo (Licence Ouverte 2.0), identique à KDE, remplace les entrées GeoNames pour les 34 969 communes françaises, y compris les cinq départements et régions d’outre-mer. Recherche locale, code du département, homonymes, fuseau et coordonnées du centre géographique ; altitude laissée automatique. GeoNames reste la source internationale. Les réglages existants ne sont pas modifiés.

- Les archives GeoNames par pays françaises complètent les communes avec les hameaux et quartiers habités, dont Sainte-Clotilde (Saint-Denis, La Réunion). Les rattachements sont indiqués seulement quand un code commune valide figure dans GeoNames. Les espaces et traits d’union sont équivalents dans la recherche ; celle-ci accepte aussi le nom et le territoire.

## Version 0.1.7 : recherche en ligne

- Mode en ligne à la demande, Open-Meteo Geocoding (GeoNames CC BY 4.0), comme KDE Store ; mode hors ligne conservé, coordonnées/altitude et géolocalisation manuelle inchangées. Aucun appel de géocodage tant que l’utilisateur ne lance pas une recherche en ligne. Temporisation, cache borné, annulation et refus de réponses invalides.
- Distribution prévue gratuite, sans publicité, abonnement ni promotion commerciale. Nouvelle politique de confidentialité requise avant la sortie publique. Ne passer au public qu'après qualification du candidat exact et prise en compte des exigences de certification Microsoft. La version 0.1.6 reste privée tant que la nouvelle soumission n'est pas publiée.
