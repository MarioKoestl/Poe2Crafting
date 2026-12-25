# POE2 Crafting Simulator – Update-Guide für Version 1.0 "Conquerors of Wraeclast"

**Erstellt:** 2026-12-14
**Quellen:** poe2db.tw, offizielle 1.0 Patch Notes (via keengamer, conquestcapped, insanebuild, exiledbench, waypost, getrekt, poebuilds, fextralife), WebSearch-Ergebnisse vom 14.12.2026
**Zweck:** Schritt-für-Schritt-Anleitung, um den Crafting-Simulator von Patch 0.5.x auf 1.0 (Conquerors of Wraeclast) zu aktualisieren.

---

## Übersicht der Änderungen

PoE2 ist am 11.12.2026 als Free-to-Play Version 1.0 erschienen. Die neue Challenge-League heißt **Conquerors of Wraeclast**. Neben zwei neuen Klassen (Duelist, Shadow), Acts 5-6 und einem Endgame-Umbau gibt es tiefgreifende Crafting-Änderungen.

---

## PHASE 1: poe2db-Daten neu exportieren

Die bestehenden Daten stammen vom 11.09.2026 (Patch 0.5.x). ALLES muss neu gezogen werden.

### Schritt 1.1: Neue ModifiersCalc-Seiten identifizieren

Die Modifiers-Übersicht auf poe2db.tw/us/Modifiers listet jetzt **79 Seiten** (vorher 64):

**Geändert – Shields aufgeteilt:**
- ALT: `Shields_str`, `Shields_str_dex`, `Shields_str_int` (3 Seiten)
- NEU: `Tower_Shields_str`, `Tower_Shields_str_dex`, `Tower_Shields_str_int`, `Crest_Shields` (4 Seiten)
- `Bucklers` bleibt unverändert, `Foci` bleibt unverändert
- **Targes** haben KEINE eigene ModifiersCalc-Seite auf poe2db (Stand 14.12.2026)

**Neu – Relics aufgesplittet (7 Seiten, vorher 1):**
- `Urn_Relic`, `Amphora_Relic`, `Vase_Relic`, `Seal_Relic`, `Coffer_Relic`, `Tapestry_Relic`, `Incense_Relic`

**Neu – Tablets (8 Seiten, vorher 0):**
- `Breach_Tablet`, `Expedition_Tablet`, `Delirium_Tablet`, `Ritual_Tablet`, `Irradiated_Tablet`, `Overseer_Tablet`, `Abyss_Tablet`, `Temple_Tablet`

**Waystones aufgeteilt (3 Seiten):**
- `Waystones_low_tier`, `Waystones_mid_tier`, `Waystones_top_tier`

**Bestehende Seiten (unveränderte Struktur, aber neue/geänderte Mods):**
Alle 17 Waffen, 3 Schmuck, 6×Gloves, 6×Boots, 6×Helmets, 7×Body_Armours, Quivers, Talismans, Bucklers, Foci, 3×Life/Mana_Flasks/Charms, 8×Jewels = restliche Seiten.

### Schritt 1.2: ModsView-JSONs aller 79 Seiten exportieren

Exakt wie beim letzten Mal: im eingebauten Browser auf jeder poe2db-Seite das JavaScript-Snippet ausführen, das den `new ModsView({...})` JSON-Block extrahiert. Ergebnis als neues Bundle `poe2db_export_v3.json` speichern.

**WICHTIG:** Auch die Rohseiten (HTML) für folgende Übersichtsseiten neu ziehen:
- `/us/Crafting`
- `/us/Stackable_Currency`
- `/us/Essence`
- `/us/Omen`
- `/us/Augment`
- `/us/Modifiers`
- `/us/Desecrated_Modifiers`
- `/us/Reforging_Bench` (jetzt evtl. Forgemaster's Bench)
- `/us/Liquid_Emotions`
- **NEU:** Seiten für Forgemark/Bloodvial-Currencies (sobald auf poe2db verfügbar)

### Schritt 1.3: Path of Building PoE2 Repo aktualisieren

Das PoB-Repo (PathOfBuildingCommunity/PathOfBuilding-PoE2) wird ebenfalls auf 1.0 aktualisiert sein. Neu klonen und die Lua-Daten erneut parsen:
- `src/Data/ModItem.lua` – neue Mods, Prefix/Suffix-Änderungen
- `src/Data/Bases/*.lua` – über 120 neue Base Types, Shield-Split
- `src/Data/ModCorrupted.lua`, `ModRunes.lua`, `Essence.lua`, `ModJewel.lua`, `ModFlask.lua`, `ModCharm.lua`
- Neue Dateien für Duelist/Shadow-Waffen prüfen

---

## PHASE 2: Datenmodell und JSON-Dateien aktualisieren

### Schritt 2.1: `item_classes.json` – Neue/geänderte Item-Klassen

**Hinzufügen:**
- `Tower Shields` (str) – ersetzt teilweise alte `Shields`
- `Crest Shields` – neue Klasse
- `Targes` – neue Klasse (Parry statt Raise Shield)
- Relic-Untertypen: Urn, Amphora, Vase, Seal, Coffer, Tapestry, Incense (falls Relics jetzt im Scope)
- Tablet-Untertypen (falls im Scope)

**Entfernen:**
- Alte `Shields`-Klasse (aufgeteilt in Tower Shields / Crest Shields / Targes)

**Ändern:**
- `modPages` für alle Shield-Varianten auf die neuen poe2db-Seitennamen umstellen
- `Stout Crossbow` aus den Crossbow-Basen entfernen (nicht mehr erhaltbar)

### Schritt 2.2: `bases.json` – Neue Base Types

- **Über 120 neue Basen** aus Acts 5-6 und den neuen Klassen (Duelist: 20+ Sword-Basen, Shadow: 20+ Dagger-Basen, 20+ Trap-Basen)
- Neue Implicits auf vielen Bows, Crossbows, Spears, Quarterstaves
- Shield-Basen auf die drei neuen Klassen aufteilen
- `Stout Crossbow` entfernen
- `Sword Spear` → umbenannt in `Bladed Spear`
- Belt-Implicits: `+1-2 Charm Slots` (vorher +1-3)
- Augment-Sockel-Limits prüfen (Charm Slots jetzt max 6 statt 3)

### Schritt 2.3: `mods.json` – Modifier-Änderungen (GRÖSSTER BLOCK)

#### 2.3a: Gem-Level-Mods – Suffix → Prefix

Alle Spell-Gem-Level-Mods ändern `gen` von `2` (Suffix) auf `1` (Prefix):

| Item-Klasse | Mod | Alter Wert | Neuer Wert | Alter Typ | Neuer Typ |
|---|---|---|---|---|---|
| Staves | +all Spell Gems | +6 | +4 | Suffix | **Prefix** |
| Staves | +specific Spell tag | +7 | +5 | Suffix | **Prefix** |
| Wands | +all Spell Gems | +4 | +3 | Suffix | **Prefix** |
| Wands | +specific Spell tag | +5 | +4 | Suffix | **Prefix** |
| Foci | +all Spell Gems | +2 | +1 | Suffix | **Prefix** |
| Sceptres | +Minion Gem levels | — | — | Suffix | **Prefix** |
| Foci | "Of Amanamu" +1-2 Minion Skills | +1-2 | +1 | Suffix | **Prefix** (neuer Mod) |

#### 2.3b: Spell-Damage-Prefixes – "increased" → "more"

Alle `% increased Spell Damage` Prefixes auf caster-Waffen werden zu `% more Spell Damage`:

| Basis | Tier-Bereich (niedrigster bis T1) |
|---|---|
| Wand (single) | 20-23% bis 52-57% more Spell Damage |
| Wand (+ Mana) | 9-10% bis 25-28% more + 17-20 bis 42-45 Mana |
| Staff (single) | 32-37% bis 88-99% more Spell Damage |
| Staff (+ Mana) | 11-14% bis 35-40% more + 34-40 bis 83-90 Mana |
| Focus (single) | 10-12% bis 20-21% more Spell Damage |

**Die genauen Tier-Werte aus poe2db neu ziehen – GGG sagte, die Werte sind "not final".**

#### 2.3c: 18 neue Waffen-Suffixes

Auf Wands/Staves:
- Curse effect
- Decay
- Extra Spell Projectiles
- Maximum Elemental Infusions
- Exposure effect
- Withered Magnitude
- Extra Power Charges
- (13 Suffixes insgesamt auf Wands/Staves)

Auf Sceptres:
- 2 Puppet Master Suffixes

Restliche 3 der 18 sind auf anderen Martial Weapons.

**→ Alle aus dem neuen poe2db-Export ziehen.**

#### 2.3d: Crit-Mods komplett überarbeiten

- **Martial Weapons:** Flat crit chance ENTFERNT. Jetzt `% increased local Critical Hit Chance`, T1: 57-66%
- **Gloves:** Crit Damage Bonus ENTFERNT, Crit Chance HINZUGEFÜGT
- **Jewels:** Crit Chance ENTFERNT, Attack Speed per Weapon Type ENTFERNT, Bleed/Blind/Daze/Incision Chance ENTFERNT
- **Meiste Jewel-Ranges verkleinert**

#### 2.3e: Wert-Änderungen bei bestehenden Mods

| Mod | Alt | Neu |
|---|---|---|
| Body Armour Life T1 | +200-214 | **+225-250** |
| Amulet Spell Damage | 27-30% | **39-45%** |
| Ring Fire/Cold/Lightning/Chaos Damage | 27-30% | **35-40%** |
| Jewellery Cast Speed | 25-28% | **21-24%** |
| "of Unmaking" | 35-38% | **35-40%** |
| 2H Martial Damage Multiplier | 1.4x | **1.3x** (ca. 9% weniger added damage mods) |

#### 2.3f: Neue Mods

- **Belt:** Neuer Prefix für Flask-Charges per Second (bis 0.56-0.62 charges/s)
- **Jewels:** 16 neue reguläre Mods, 14 neue Time-Lost Mods (Duelist/Shadow/Warrior-bezogen)
- **Radius-Jewels:** 30% weniger Radius (auch bestehende)
- Neue Mods auf den über 120 neuen Basen

#### 2.3g: Thrud's Might / Expedition-Mods

- Thrud's Might lässt Items NICHT mehr höhere Speed- oder Crit-Mod-Werte rollen

#### 2.3h: Desecrated-Mods

- Beschreibung klärt: Desecrated Mods **können nicht gefractured werden**
- Flag `canFracture: false` hinzufügen

### Schritt 2.4: `currencies.json` – Currency-Änderungen

#### 2.4a: Neue Currencies (Conquerors of Wraeclast League)

| Currency | Ziel | Effekt |
|---|---|---|
| **Crimson Iron** | Rare Weapons/Quivers, ilvl ≤ 64 | Applies Forgemark to chosen modifier |
| **Scarlet Hide** | Rare Armour/Belts, ilvl ≤ 64 | Applies Forgemark to chosen modifier |
| **Vermilion Gold** | Rare Jewellery, ilvl ≤ 64 | Applies Forgemark to chosen modifier |
| **Bloodvial of Rithva** | Rare Amulets/Rings, min mod lvl 65 | Applies Bloodmark to chosen suffix |
| **Bloodvial of Komaki** | Endgame gear, min mod lvl 65 | Applies Bloodmark |
| **Bloodvial of Eldra** | Endgame gear, min mod lvl 65 | Applies Bloodmark |

**Forgemark-Mechanik:**
- Markiert einzelne Mods auf einem Rare Item
- Mehrere Forgemarks können mehrere Mods gleichzeitig markieren
- Am **Forgemaster's Bench** (vorher Reforging Bench): alle markierten Mods werden durch neue zufällige **Fractured** Mods ersetzt
- Fractured Mods können NICHT erneut Forgemarked werden

**Bloodmark-Mechanik:**
- Wie Forgemark, aber der Ersatz-Mod kommt aus spezialisierten "Bloodline Pools" statt dem normalen Mod-Pool
- Kann Mods enthalten, die Active Skills auf Rare Items gewähren

#### 2.4b: Geänderte Currencies

| Currency | Änderung |
|---|---|
| **Fracturing Orb** | Braucht jetzt mindestens **4 fracturable Mods** (Desecrated zählen NICHT) |
| **Blazing/Chilling/Crackling/Void Flux** | Ändert jetzt nur **EINEN** zufälligen Mod (vorher: konnte mehrere ändern) |
| **Essence of the Breach** | +20% Maximum Quality ist jetzt ein **Fractured Modifier** (belegt einen Slot) |

#### 2.4c: Reforging Bench → Forgemaster's Bench

- Umbenennung, 3-für-1-Rezepte unverändert
- Neue Funktion: Forgemark-Reforging (siehe oben)
- **Gem Reshaping** beim Hooded One (nicht Bench): Skill/Support Gems → Uncut Gems gleichen Levels (für Gold)

#### 2.4d: Currency-Stacking-Änderung

- Wiederholtes Anwenden derselben Currency verbraucht jetzt den ganzen Stack bevor zum nächsten gewechselt wird (neuester Stack zuerst)

### Schritt 2.5: `alloys.json` – Alloy-Änderungen

| Alloy | Änderung |
|---|---|
| **Celestial Alloy** | Martial Weapons: jetzt **5-8% increased Crit Chance** (vorher: Attack Speed) |
| **Swift Alloy** | Belts: **Flask Charges per Second ENTFERNT** |

**Omen-Klarstellung:** Omen of Sinistral/Dextral Crystallisation funktioniert auch mit Alloys (war vorher unklar, keine Funktionsänderung).

### Schritt 2.6: `omens.json` – Omen-Änderungen

**ENTFERNT (nicht mehr erhaltbar):**
- `Omen of Chaotic Rarity`
- `Omen of Chaotic Quantity`
- `Omen of Chaotic Monsters`
- `Omen of Chaotic Effectiveness`

**GEÄNDERT:**
- Alle Abyssal Omens: Drop-Rate skaliert jetzt mit Item Quantity
- Amanamu's Void Omens: nur noch **Chance** zu droppen (vorher: garantiert)
- Omen of Sinistral/Dextral Crystallisation: Text klärt, dass sie auch mit Alloys funktionieren

**Omen of Recombination:** Weiterhin ohne Beschreibungstext auf poe2db – Status OFFEN.

### Schritt 2.7: `essences.json` – Essence-Änderungen

- **Essence of the Breach:** +20% Max Quality ist jetzt Fractured Modifier
- Alle anderen Essenzen: Werte aus neuem poe2db-Export prüfen (mögliche Rebalancing)

### Schritt 2.8: Runen / Socketables (`augments` Daten)

**Geändert:**
| Rune | Alt | Neu |
|---|---|---|
| Desert/Glacial/Storm (Wand/Staff) | 6-12% extra Elemental Damage | **12-18%** |
| Iron Rune | 20-35% increased Spell Damage | **25-60%** |
| Body Rune | — | Mehr Life auf Armour, mehr ES auf Wand/Staff |
| Rune of Acrobatics | Acrobatics | **Rune of Liberation**: +1 Charm Slot in Weapon |

**Neu:**
- **Soul Core of Vizoma** (neuer Soul Core)
- **7 neue Aldur's Legacy Runes** (alle jetzt Socket-Bound)
- Soul Core of Quipolatl: Limit 1 pro Item

**Entfernt/Geändert:**
- **Vision Runes** droppen nicht mehr
- **Legacy of Kingsguard** deaktiviert (bestehende Items behalten ihn)
- Alle Aldur's Legacy Runes sind jetzt **Socket-Bound** (vorher nicht)
- Astrid's Creativity ist jetzt Socket-Bound

### Schritt 2.9: Quality und Sanctification

- **Quality-Cap:** 50% (vorher 40%)
- **Sanctification:** Roll-Range 78-122% (vorher 80-120%)
- Atlas-Option für Essence-Corruption: 13% Chance auf zweite Corruption

### Schritt 2.10: Vaal Cultivation

- Vaal Cultivation Orb kann Redflare Conduit's Power-Charge-Line nicht mehr entfernen
- Rathpith Globe verliert 2 Mana-basierte Cultivation-Ergebnisse
- 2 neue Cultivation-Ergebnisse (jeweils 4% max Life/s Kosten):
  - 7% increased DoT + 3% increased Decay per 100 max Life
  - Minions 7% increased Damage + 2% increased Crit Chance per 100 max Life

### Schritt 2.11: `config.json` – Konfigurierbare Annahmen aktualisieren

- Quality-Cap: 40 → 50
- Sanctification-Range: 80-120 → 78-122
- Charm Slots max: 3 → 6
- Fracturing Orb min Mods: 4 (und Desecrated zählen nicht)
- 2H-Damage-Multiplikator: 1.4 → 1.3

---

## PHASE 3: Engine-Logik anpassen

### Schritt 3.1: Forgemark/Bloodmark-System implementieren

Neues Crafting-System:
1. `Forgemark`-Status auf einzelnen Mods eines Items (boolean Flag)
2. Forgemark-Currencies: können auf Rare Items angewendet werden, markieren einen gewählten Mod
3. Forge-Reforging am Forgemaster's Bench:
   - Alle markierten Mods entfernen
   - Für jeden entfernten Mod: neuen zufälligen Mod aus dem normalen Pool rollen
   - Neue Mods werden automatisch `fractured`
   - Fractured Mods können nicht erneut markiert werden
4. Bloodmark: wie Forgemark, aber mit speziellen Mod-Pools (Bloodline Pools)
   - Diese Pools müssen aus poe2db extrahiert werden (neue Kategorie, sobald verfügbar)

### Schritt 3.2: Fracturing-Logik anpassen

- `canFracture(mod)` Funktion: `false` wenn Mod desecrated ist
- `canApplyFracturingOrb(item)`: mindestens 4 Mods mit `canFracture == true`
- Essence of the Breach: Mod mit Flag `fractured: true` hinzufügen

### Schritt 3.3: Flux-Logik ändern

- Alle Fluxes (Blazing/Chilling/Crackling/Void): ändern genau **1 zufälligen** Mod
- NICHT mehr: alle Mods eines Typs ändern

### Schritt 3.4: Prefix/Suffix-Zuordnung für Gem-Level-Mods

- Alle Spell-Gem-Level-Mods → `gen: 1` (Prefix)
- Sceptre Minion-Gem-Level-Mods → `gen: 1` (Prefix)
- Betrifft die Mod-Pool-Berechnung: Gem-Levels konkurrieren jetzt mit Damage-Prefixes

### Schritt 3.5: Spell-Damage-Mod-Typ ändern

- Keyword `increased` → `more` für caster-weapon damage prefixes
- Dies ist ein anderer Damage-Multiplikator-Typ im Spiel (more = multiplikativ)
- Im Simulator relevant für Wahrscheinlichkeitsanzeige und Mod-Text

### Schritt 3.6: Crit-System überarbeiten

- Martial Weapons: Flat crit aus Pool entfernen, `% increased local Critical Hit Chance` hinzufügen
- Gloves: Crit-Damage-Bonus-Mods entfernen, Crit-Chance-Mods hinzufügen
- Jewels: Crit-Chance, weapon-specific attack speed, bleed/blind/daze/incision entfernen

### Schritt 3.7: Shield-Klassen aufteilen

- Engine muss Tower Shields, Crest Shields und Targes als separate Klassen behandeln
- Mod-Pool-Mapping auf die neuen poe2db-Seiten

### Schritt 3.8: Omen-Validierung

- 4 Chaotic Omens als `removed: true` markieren oder komplett entfernen
- Crystallisation-Omens: auch bei Alloy-Anwendung berücksichtigen

### Schritt 3.9: Alloy-Updates

- Celestial Alloy: neuen Mod für Martial Weapons
- Swift Alloy: Belt-Mod entfernen

### Schritt 3.10: Currency-Stacking-UI

- Bei wiederholtem Anwenden: ganzer Stack wird verbraucht bevor zum nächsten gewechselt wird

---

## PHASE 4: poe2db-Seiten im Browser neu exportieren

### Schritt 4.1: ModsView-Export-Script aktualisieren

Das bestehende Script (Abschnitt 6 in STATUS.md) funktioniert weiterhin. Aber:
- **79 Seiten** statt 64 anfahren
- Neue Seitennamen verwenden (Tower_Shields_str etc.)
- Relic- und Tablet-Seiten optional (nicht im Simulator-Scope)

Vollständige Liste der zu exportierenden Seiten:

```
// Weapons (17)
Claws, Daggers, Wands, One_Hand_Swords, One_Hand_Axes, One_Hand_Maces,
Sceptres, Spears, Flails, Bows, Staves, Two_Hand_Swords, Two_Hand_Axes,
Two_Hand_Maces, Quarterstaves, Crossbows, Traps

// Other Equipment (3)
Talismans, Quivers, Belts

// Jewellery (2)
Amulets, Rings

// Off-hand (5) – NEU: Shield-Split
Bucklers, Foci, Tower_Shields_str, Tower_Shields_str_dex,
Tower_Shields_str_int, Crest_Shields

// Armour – Gloves (6)
Gloves_str, Gloves_dex, Gloves_int, Gloves_str_dex,
Gloves_str_int, Gloves_dex_int

// Armour – Boots (6)
Boots_str, Boots_dex, Boots_int, Boots_str_dex,
Boots_str_int, Boots_dex_int

// Armour – Helmets (6)
Helmets_str, Helmets_dex, Helmets_int, Helmets_str_dex,
Helmets_str_int, Helmets_dex_int

// Armour – Body Armours (7)
Body_Armours_str, Body_Armours_dex, Body_Armours_int,
Body_Armours_str_dex, Body_Armours_str_int, Body_Armours_dex_int,
Body_Armours_str_dex_int

// Flasks & Charms (3)
Life_Flasks, Mana_Flasks, Charms

// Jewels (8)
Ruby, Emerald, Sapphire, Diamond, Time-Lost_Ruby, Time-Lost_Emerald,
Time-Lost_Sapphire, Time-Lost_Diamond
```

**Gesamt: 69 Equipment-Seiten** (ohne Relics/Tablets/Waystones – außerhalb des Simulator-Scopes)

### Schritt 4.2: Übersichts-Seiten exportieren

```
Crafting, Stackable_Currency, Essence, Omen, Augment,
Modifiers, Desecrated_Modifiers, Liquid_Emotions
```

Plus neue Seiten für Forgemark/Bloodvial-Items (falls auf poe2db vorhanden).

### Schritt 4.3: Export ausführen

1. Im eingebauten Browser poe2db.tw öffnen
2. Für jede Seite das ModsView-Extraktions-Script ausführen
3. Alles in `poe2db_export_v3.json` Bundle speichern
4. Bundle nach `C:\Development\POE2Crafting\research\poe2db\` verschieben

---

## PHASE 5: Parse-Scripts aktualisieren und ausführen

### Schritt 5.1: `tools/poe2db_parse.py` anpassen

- Neue Seitennamen für Shields (Tower_Shields_*, Crest_Shields)
- Prüfe auf neue ModsView-Kategorien (z.B. für Forgemark/Bloodvial-Mods)
- Mod `gen`-Feld: Validiere, dass Gem-Level-Mods jetzt `ModGenerationTypeID: 1` (Prefix) haben

### Schritt 5.2: `tools/poe2db_items.py` anpassen

- Neue Currencies aus Stackable_Currency extrahieren (Forgemark-Items, Bloodvials)
- 4 Chaotic Omens als entfernt markieren
- Neue Runen und Soul Cores

### Schritt 5.3: `tools/build_datastore.py` anpassen

- Shield-Klassen-Split
- Neue Base Types aus PoB
- Neue Mods und geänderte Mod-Werte
- Neue Currency-Einträge

---

## PHASE 6: Verifikation

### Schritt 6.1: Mod-Verifikation

Für jede der 69 Equipment-Seiten:
- Zähle Mods je Kategorie (normal, corrupted, desecrated, essence, perfect_essence, socketable, bonded, etc.)
- Vergleiche mit 0.5-Stand → neue/entfernte Mods identifizieren
- Prüfe, dass alle Gem-Level-Mods jetzt Prefix sind
- Prüfe die neuen Suffix-Pools (Curse effect, Decay, etc.)
- Prüfe neue "more" statt "increased" Spell Damage Werte

### Schritt 6.2: Currency-Verifikation

- Alle Forgemark/Bloodvial-Currencies vorhanden
- 4 Chaotic Omens entfernt
- Flux-Beschreibungen aktualisiert
- Fracturing-Orb-Bedingung aktualisiert
- Alloy-Änderungen korrekt

### Schritt 6.3: Base-Verifikation

- Shield-Split korrekt (Tower/Crest/Targe)
- Neue Basen vorhanden (120+ neue)
- Stout Crossbow entfernt
- Belt-Implicits geprüft

---

## PHASE 7: Alte League-Daten bereinigen

### Was zu entfernen/aktualisieren ist:

1. **Chaotic Waystone Omens** – komplett entfernen (4 Stück)
2. **Vision Runes** – als nicht mehr erhaltbar markieren
3. **Legacy of Kingsguard** – deaktiviert
4. **Stout Crossbow** – aus Basen entfernen
5. **Alte Shield-Klassen** (Shields_str etc.) – durch neue ersetzen
6. **Veraltete Mod-Werte** – alle Werte aus dem neuen Export übernehmen, nicht alte mischen
7. **5-Modifier-Jewels** – das System mit Ancient Potent Liquid Contempt's Extra-Slot ist weg; Mods sind jetzt Fractured
8. **Alte "increased Spell Damage" Prefixes** auf caster Weapons – komplett durch "more" ersetzen
9. **Flat crit chance auf Martial Weapons** – komplett entfernen, durch increased local ersetzen
10. **Crit Damage Bonus auf Gloves** – entfernen
11. **Jewel-Mods** die entfernt wurden: crit chance, weapon-specific attack speed, bleed, blind, daze, incision

### Was NICHT zu entfernen ist:

- Desecration (Knochen-System) – bleibt im Spiel
- Essenzen – bleiben (nur Breach geändert)
- Alloys – bleiben (nur Celestial und Swift geändert)
- Runen-System – bleibt und wurde erweitert
- Expedition/Kalguuran-Mods – bleiben
- Breach-Mods – bleiben

---

## PHASE 8: Knowledge Base und Projekt-Dokumentation aktualisieren

### Schritt 8.1: `KNOWLEDGE_BASE.md` im Claude-Projekt "POE 2" aktualisieren

- Alle Abschnitte auf 1.0-Stand bringen
- Neue Abschnitte: Forgemarks/Bloodmarks, Shield-Split, neue Suffixes
- OFFEN-Liste aktualisieren (einiges davon jetzt geklärt)

### Schritt 8.2: `STATUS.md` aktualisieren

- Datenexport-Stand: 11.09.2026 → Datum des neuen Exports
- Phasenplan aktualisieren
- Neue offene Fragen dokumentieren

### Schritt 8.3: Code-Dateien in `C:\Development\POE2Crafting` aktualisieren

- Alle JSON-Dateien in `data/` neu generieren
- Parse-Scripts in `tools/` anpassen
- Engine-Code anpassen (falls bereits vorhanden)

---

## Zusammenfassung: Reihenfolge der Arbeitsschritte

| # | Schritt | Abhängigkeit |
|---|---|---|
| 1 | PoB-Repo neu klonen (1.0-Version) | — |
| 2 | poe2db ModsView-Export aller 69 Seiten im Browser | — |
| 3 | poe2db Übersichtsseiten exportieren | — |
| 4 | Parse-Scripts anpassen | 2, 3 |
| 5 | `build_datastore.py` anpassen | 1, 4 |
| 6 | JSON-Dateien neu generieren | 5 |
| 7 | Verifikation: Mods, Currencies, Basen | 6 |
| 8 | Engine-Logik anpassen (Forgemark, Fracturing, Flux, Prefix/Suffix, Crit, Shields) | 6 |
| 9 | Alte League-Daten bereinigen | 7 |
| 10 | Knowledge Base + STATUS.md aktualisieren | 7 |
| 11 | Endtest: Ein Item durch alle neuen Crafting-Pfade simulieren | 8, 9 |

---

## Offene Punkte (zum Klären mit Mario oder bei nächster Recherche)

1. **Forgemark/Bloodvial genaue Mechanik:** poe2db hat diese Items noch nicht vollständig dokumentiert. Bloodline-Pools für Bloodmarks sind unbekannt.
2. **Targes ModifiersCalc:** Targes haben keine eigene Seite auf poe2db – prüfen ob sie einen eigenen Mod-Pool haben oder Crest Shields teilen.
3. **"More" Spell Damage Werte:** GGG sagte "not final" – nach Launch-Hotfixes prüfen.
4. **Neue Suffixes genaue Werte:** 18 neue Weapon-Suffixes müssen komplett aus poe2db gezogen werden.
5. **Relic- und Tablet-Scope:** Sollen die 15 neuen ModsView-Seiten (7 Relics + 8 Tablets) mit aufgenommen werden?
6. **Omen of Recombination:** Weiterhin ohne Beschreibung – aktiv oder nicht?
7. **Corrupted Essence Atlas-Option:** 13% Chance auf zweite Corruption – wie im Simulator abbilden?
