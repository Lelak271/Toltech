# Next Steps
## Court terme

 
	1. XXX pas forcement --- Migrer les loggers de `DatabaseService` vers `DomainService`
2. Revoir le comportement du scroll sur le header Eyes
	3. XXX Revoir la gestion du `IsDirty` sur la Combobox du `DataVm`
4. A FAIRE !!!!!! Pièce similaire sur un contact — ne pas afficher la part dans la CB, ou déclencher une alerte
5. Contact similaire — afficher une indication visuelle
	6. XXX Contrainte d'unicité sur le nom d'un requirement --- fait aussi sur part et modeldata
7. **[Engine]** Intégrer les tolérances de requirement dans le moteur de résultats
	8. XXX Afficher les requirements désactivés (`IsActive = false`) en grisé sur la `ResultPage`
9. Trier les modèles par date de modification, le plus récent sélectionné par défaut
	10. XXX Rafraîchir les compteurs parts / requirements à l'ouverture et à la suppression d'un modèle
	11. Interdire les noms vides pour une part créée via le TreeView
12. Évaluer l'ajout de VM pour les panels (coût/bénéfice probablement défavorable)
	13. Safeguard pour la création de data si `PartId` n'existe pas
	14. Binding `PageModel` sur le modèle actif
	15. ComboBox de requirement qui ne garde pas le binding
	16. Erreur lors du calcul car le binding `PartId` 1/2 des exigences n'est pas mis à jour directement
	17. Sauvegarde qui incrémente le naming à chaque fois → ne pas prendre en compte son propre nom DB
	18. Erreur lors du close `PartDBPage` ?? Laquelle
19. Voir la regle : Utiliser le constructeur principal (IDE0290) et les regle Messages d'erreur de compilation
	1. Refresh de l'ui apres association du modele 
	

## Moyen terme

	- Introduire un service d'instanciation centralisé pour les services et VM, afin de décharger le `MainVM` (DI) pas forcement neccesaire surachitecture
- Refonte de la page d'accueil (modèles récents, version, utilisateur, tâches utilisateur, about, documentation, etc.)
- Logo animé
- Gestion des erreurs de base de données (fallback)
- Mise en place du Ctrl+Z (session complète — chantier majeur)
- Mettre en place le pattern de validation name, error etc... (behaviors trigger)

## Long terme

- Intégration des éléments métiers
- Liaisons cinématiques
- Tolérances de réglages
- Multi-tolérances
- Indicateur visuel de valeur incohérente

# Ideas

- Pop-up personnalisé pour l'état pré-calcul, en remplacement des MessageBox standards
- Suppression via le ruban : ouvrir le TreeView flottant pour permettre la multi-sélection et la suppression groupée — à étudier si un panneau dédié est déjà affiché (data ou req)

--- 
17/10/2026
Le refactor sera traité progressivement, avec les objectifs suivants :

Découpler ModelData des ViewModels : retirer ToleranceGroupViewModel, ToleranceSlotViewModel et CreateToleranceGroups() de cette classe.
Créer ModelDataViewModel : y déplacer la construction des six groupes N, T1, T2, Rn, RT1 et RT2, ainsi que la propriété ToleranceGroups.
Conserver le fonctionnement existant : garder les propriétés de tolérance persistées, SQLite et les PropertyAdapter.
Préserver les bindings WPF : identifier les modifications nécessaires aux DataContext et aux chemins de binding.
Vérifier l'initialisation : déterminer où ModelData est construit et quand les groupes sont actuellement créés.

Priorité : améliorer la séparation entre modèle et présentation sans réécrire le système de tolérances.

---
19/10/2026
Refactor du modèle de tolérances
Centraliser les tolérances dans le modèle Tolerance : supprimer progressivement les nombreuses propriétés de tolérance actuellement présentes dans ModelData et utiliser une référence vers un objet Tolerance pour chaque tolérance associée à une position donnée.
Gérer les sources de tolérances : permettre à chaque tolérance d'être liée à une base de données interne ou externe, tout en conservant une architecture extensible.
Prévoir l'interopérabilité des données : anticiper la compatibilité avec des sources de données externes, notamment les formats Excel, CSV et JSON.
Introduire des tolérances locales temporaires : permettre de créer des tolérances propres à une analyse, sans les enregistrer dans la base de données permanente. Leur attribuer un identifiant temporaire distinctif, par exemple à partir de int.MaxValue en décrémentant, afin d'éviter les collisions avec les identifiants persistants.
Garantir l'indépendance des analyses : une tolérance temporaire doit pouvoir être utilisée, modifiée et supprimée dans le contexte d'une analyse sans affecter les données permanentes ni les autres analyses.

Objectif : dissocier les données géométriques et d'assemblage de la gestion des tolérances, simplifier ModelData et préparer Toltech à exploiter plusieurs sources de tolérances.

---
22/10/2026 
Liste des tâches à réalisées

		Corriger les NumberBox liés au point de direction dans le panel REQ.
		Mieux gérer les NumberBox : refuser les lettres, accepter les points et les virgules comme séparateur décimal.
		Empêcher les ComboBox d’afficher la même pièce : afficher un message d’erreur si la pièce est déjà sélectionnée.
		Ajouter la sauvegarde automatique quand on active ou désactive une donnée.
		Adapter le ruban principal : les images sont rognées à certains endroits.
		Ajouter un bouton light mode / dark mode en haut à droite de la fenêtre principale.
Corriger l’affichage des données inversées dans le TreeView (priorité moyenne).
Pour l’attribut, afficher uniquement le nœud sélectionné et non tous ses parents (priorité faible).

---
24/10/2026 
Liste des tâches à réalisées
=> Double clique treeview engendre un changement de page pour l'ux 
		Revoir le temps lors du changement de tab qui semble un peu trop long : Modification de l'apparition des pages mais il reste une latence sur Data et Req induit par la structure des Panels. Pour le moment pas de chnagement pour palier à cela

---
25/10/2026
Mettre les lang Loc sur la class ValidationRule 
=> Améliorer l'analyse avant les résultats (Nouvelle fenetre moderne pour analyse poussé de l'isostatisme et optimistion
des liaiosn ou directions des liaisons)

--- 
04/11/2026 
Mettre en place le meme pattern pour la selection CAD sur le panel requirement
		Mettre drapeau en haut à droite ( voir si dll pourrait être pertinent)
Scroll à remettre en place pour les eyes button 
Revoir la logique complete du treeview + epingler le tree 
mettre en place le dernier modele en cours et la retenir la page finale avant fermeture
Ajouter image sur db tolérance pour uniformiser les DB
Traduction panel tolerance 

08/11/2026
Ajouter la fonction "double clic" sur la barre latérale du TreeView comme chez Excel
Toujours dans le Treeview, comprendre pourquoi on ne peut renommer avec un tiret 
		Trouver une solution pour que le texte de la combo box part1 et 2 soit toujours visible 
Activer le tooltip
Bug de Isdirty sur la DB Part lorsqu'on la Fixe depuis DataPage 
		Changement de nom de part attention bug req et data 

---
09/11/2026
tree qui affiche la selection de la part ou req, 
complexe UI => ajout dune surbriance sur la/les datas visible a lecran
---
12/11/2026
		passage en bus event, ne pas oublie  WeakReferenceMessenger.Default.UnregisterAll(this); 
---
15/11/2026 
Création de req doit respecter le node parent duquel provient laction,
et ne doit pas apparaitre dans l'ui siu ce nes pas le folder courant en vue 
---
19/11/2026
ComboBex req a revoir
Mettre en place la dir t2 poru les linkage
Gestion multi point
deplacer modele 
definir les optios dans datas pour template et linkage
Mettre en anglais le nom des link et template pour les tooltip 
---
25/11/2026
		Mettre en place icon pour decteter tolerance DB dans la cdc
		Mettre en place la vlaeur db si bool est true
		manipulation des tol possible
reduction de la hauteur de lexpander des cdc 
		chargent auto apres calcul
		pourquoi la lifne na pas dinfluence ATTENTION
mieux gerer comprtement de la view cdc 
ameliration de la db tol en genral avec aspect iso 
+ lien cdc viewer plus tard
mettre target sur exigence
+ revoir naming des proprietes Db attention au xaml 
+ fichier db obsolete 

Methode stat dans Solver a implemeneter
verifier stabiliter torsor car modification en ce jour
cleaner code solver, 
cleaner code JSON + uniformiser les class  


29/11/2026

		rajout de la contribution par exigence avec stat aussi 
		mettre les target dans panel req
		mettre barre hori pour pourcentage dune liaions 

prednre req result complet pour stat est par reset localement 

mettre couleur sur border target dans stack chain si depasse resultat
Binding req sur page result ==> changement de nom 