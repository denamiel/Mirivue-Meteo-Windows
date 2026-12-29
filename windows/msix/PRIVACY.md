# Politique de confidentialité — Mirivue Météo / Privacy policy

## Français

Mirivue Météo est un widget de bureau libre (licence MIT), sans compte dans l'application, publicité, télémétrie ni suivi d'utilisation. La localisation n'est jamais recherchée automatiquement au démarrage. L'utilisateur choisit une ville dans l'index intégré API Géo / GeoNames (recherche locale, sans requête réseau), saisit des coordonnées, ou clique volontairement sur « Me localiser ». Dans ce dernier cas, après information et autorisation, le service de localisation Windows fournit une position ponctuelle. Le service de Windows est soumis à la [politique de confidentialité de Microsoft](https://privacy.microsoft.com/fr-fr/privacystatement) ; son accès peut être désactivé dans Paramètres Windows > Confidentialité et sécurité > Localisation. Mirivue Météo ne suit pas les déplacements en arrière-plan.

La position détectée est arrondie à trois décimales (environ 100 m) et proposée à l'utilisateur ; aucune requête météo pour ce nouveau lieu n'est effectuée avant son enregistrement. L'altitude est facultative. Pour obtenir les prévisions, l'application envoie à MET Norway, par HTTPS, uniquement les coordonnées du lieu choisi (latitude, longitude et, si disponible, altitude), ainsi que les métadonnées techniques HTTP (dont l'adresse IP et l'identifiant de l'application). Le service traite ces informations selon sa [politique de confidentialité](https://www.met.no/en/About-us/privacy). Le nom du lieu et les recherches de ville ne sont pas transmis. Les prévisions sont mises en cache localement. Les réglages, coordonnées, position du widget et dernier bulletin sont conservés dans le stockage local de l'utilisateur.

Le verre dépoli lit le papier peint Windows via l'API système IDesktopWallpaper et calcule le flou localement. Aucune capture d'écran, lecture des autres fenêtres ou transmission du papier peint. Le widget n'exige pas de droits administrateur et ne démarre pas automatiquement sauf activation volontaire de la fonction native de Windows.

La désinstallation depuis les paramètres de Windows supprime le paquet et ses données privées. La version portable, si elle existe, reste indépendante : elle peut être supprimée manuellement après fermeture, et ses données sont dans `%LOCALAPPDATA%\MeteoWindows`.

Pour une question ou un signalement : [GitHub](https://github.com/denamiel/Mirivue-Meteo-Windows/issues). Ne publie pas d'informations personnelles dans un ticket.

## English

Mirivue Météo is an open-source desktop widget (MIT licence) with no in-app account, advertising, telemetry or usage tracking. Location is never requested automatically at startup. Choose a city in the embedded API Géo / GeoNames index (offline search), enter coordinates manually, or explicitly select “Use my location”. After explanation and permission, Windows location services provide a one-time position. Windows location services are subject to the [Microsoft Privacy Statement](https://privacy.microsoft.com/en-us/privacystatement); you can disable location access in Windows Settings > Privacy & security > Location. Mirivue Météo does not track movement in the background.

The detected position is rounded to three decimal places (approximately 100 m) and presented for review. No forecast request for the newly suggested position is sent until the user saves it. Elevation is optional. To retrieve forecasts, the app sends only the selected location's latitude, longitude and, if available, elevation to MET Norway over HTTPS, along with ordinary HTTP metadata (including IP address and app identifier). The service handles this data under its [privacy policy](https://www.met.no/en/About-us/privacy). Place names and city searches are not transmitted. Forecasts are cached locally. Settings, coordinates, widget position and latest forecast remain in the user's local storage.

The frosted glass effect reads the Windows wallpaper using IDesktopWallpaper and blurs it locally. No screen capture, reading of other windows, or wallpaper upload. The app does not require administrator privileges and starts automatically only if the user enables the native Windows startup setting.

Uninstalling via Windows Settings removes the package and its private data. The portable version, if present, remains separate: close it before removing it manually; its data is in `%LOCALAPPDATA%\MeteoWindows`.

Questions or reports: [GitHub](https://github.com/denamiel/Mirivue-Meteo-Windows/issues). Do not post personal data in issues.
