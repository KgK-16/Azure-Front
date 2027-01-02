# Weapon profiles and hardpoints

[Catalog](../Assets/AzureFront/Lab/Resources/Weapons) · [Batteries](../Assets/AzureFront/Lab/Resources/Batteries) · [Vehicles](../Assets/AzureFront/Lab/Resources/Vehicles) · [Loader](../Assets/AzureFront/Combat/WeaponRegistry.cs)

## Add a compatible round

1. Duplicate one matching JSON file in Lab/Resources/Weapons. Give it a unique, stable id, a short label for the HUD and an order. IDs ignore case. Sorting uses order and then ordinal ID. Keep tags case sensitive. Rebuild the player after editing.
2. Use Shell for a bullet or gun shell. Supply damage, penetration, blast, capacity, speed, curve, gravity and lifeTicks. A shell uses the shared ballistic pool and has no seeker or store object. ReferenceAP120 is a non-firing calibration payload. Decoy selects a dispenser charge profile. The flare pool still has eight simultaneous slots per carrier.
3. Missile and Bomb profiles carry their own store properties. Keep values explicit, including the sensor, path, cone, response, focus, flight duration, motor and control settings. The five missiles start with matching movement settings in separate files. Paths, seeker behavior and baked drag curves remain shared implementations. Durations ending in Ticks use 50 ticks per second.
4. Bind the profile to a carrier. A vehicle chooses its decoy ID and release intervals. Its hardpoints list defines mount type, default load, allowed IDs or tags, reserve and reloadTicks. Reserve counts extra rounds after the loaded one. Airship cells include local position in metres. Aircraft hardpoints follow the physical stores array in order and take positions from that array, including vehicle pylons overrides. Keep station count and geometry owner indices aligned.
5. For a gun feed edit or duplicate a battery in Lab/Resources/Batteries. Give a new battery a unique ID and reference it from the airship battery field. Each supported battery binds three distinct Shell IDs to primary, secondary and defence feeds. Timing and display names belong to the battery. Gun geometry belongs to the airship setup.

## Compatibility

This external mount accepts the standard missile family and exactly one additional named store.

    {
      "mount": "External",
      "load": "Heat",
      "tags": ["standard-missile"],
      "allowed": ["Glide"]
    }

Any matching tag or explicitly allowed ID admits the item once. Omit tags for a strict allowlist. Omit allowed for tag-only matching. The initial load must qualify. A new matching tag can expand the menu on every compatible mount. Shells, reference payloads and decoys never enter the store list.

Alt + P cycles the selected station in catalog order. Alt + R cycles the default aircraft layout and uniform kits accepted at every station. Normal reset restores each initial ID. The cleanStart flag then empties the racks on Recon. Station options compile when racks are created. The flight loop uses handles and compiled properties.

## Deck launch and ASM-11

[ASM-11](../Assets/AzureFront/Lab/Resources/Weapons/ASM11.json) uses the deck-vls tag, the existing optical seeker and the ShallowArc path. All 16 S-70 cells start with this store. The Sandbox drone owns an independent Heat rack for incoming IR training. Balance values start from the Camera game profile. The supplied drawing informed the original 1,536-triangle mesh. Tools/BakeStore.py writes ASM11.bytes and checks its envelope. The mesh is 7.2 m long and spans 1.479 m inside the configured 7.6 m depth and 2.0 by 2.6 m hatch. Depth is an authored gameplay envelope. The SP2 hull contains closed surfaces rather than modeled internal tubes.

The supplied launch video around 35–40 s and 43–46 s shows a rising body, brief lateral plumes and a bent trail. The game uses a timed departure animation with separate nose and travel directions. It does not reproduce a real propulsion system. Each S-70 cell reserves the designation while its cover opens for 25 simulation ticks. The carrier and designation are checked again at release. A rejected launch leaves the store loaded. The lid stays clear during ejection and closes over the same duration. Artificial inbound training shots bypass the ship doors.

After the 25-tick lid opening, the cold launch carries the ship velocity including rotation at the cell. The 2000 kg store uses a center at local Z zero, halfway between the mesh endpoints at ±3.6 m. The nose and tail are rigid stations on this body, without separate colliders. Their signed offsets are in the weapon profile.

A two-second rise precedes the one-second nose control window. The vertical envelope remains authored. A visible team track can refresh the cue. A limited nose input rotates the body using the motion at the forward station. Angular velocity is integrated instead of setting pitch from animation time. The profile sets the nose force limit and turnResponse independently of the forward launch assist. The assist distributes turnSpeed across the turn window so braking pulses do not add forward speed. Four animated outlets share this input, with a small pilot flame on each. The tail station supplies local flow and a mass-limited turn budget in powered flight. Flaps are represented by their aggregate effect.

Ignition at tick 150 starts exhaust and heat. Carrier drift persists through ignition and fades over 75 powered ticks. ShallowArc uses drivePower as a net force in game units divided by store mass, overriding the generic thrust field. The speed controller includes longitudinal losses in the net budget and keeps the direction from the shared simulation. Cruise is 700 m/s. Seven seconds is measured from ignition on the 5 km level fixture. The motor still cuts off at absolute age 1500 ticks. This is a simplified gameplay model without individual propellant or motor simulation.

The shallow route requests a 0.75% midpoint rise over the chord to optical lead for all target heights. Actual height depends on steering and motion. No terrain following or altitude switch. Terrain can obstruct shots. See the [repeated trace](Areas/10.md) for measurements.

The local presentation shares a bounded 4,096-puff pool across missiles. Fresh exhaust expands and sheds velocity, then drifts and fades independently of the shooter. The launch cloud and lateral bursts are separate emissions. Drift is visual and does not modify physics, detection or visibility rules.

## Player salvo

F selects missiles after CIWS in local ship sessions. Space snapshots the Skirmish target stack newest first or uses the single selected Sandbox target. Alt + K uses the same queue. K fires one cell. The queue checks the original sensor identity and launch eligibility before opening each cell and again at release. Lost, dead or incompatible targets are skipped. A second request cannot append duplicates to an active queue. Later selection edits and switching weapons leave the initial snapshot intact. Reset and destruction clear the queue.

S-70 launchTicks is 200 at 50 Hz. With equal 25-tick doors and no prior cooldown, three accepted releases occur at ticks 25, 225 and 425. HUD QUEUED excludes the cell currently opening. WAIT counts down to the next opening. AI and remote crew retain their separate otherLaunchTicks setting.

## Boundaries and verification

LabBuild.Windows validates the catalogs and carrier references. Blank or duplicate IDs, unresolved tags, incompatible loads, invalid gun feeds and mismatched aircraft station counts fail registration. The catalog limit is 256 entries including reference and decoy records. Use stable IDs in content. Dense byte handles belong to the current catalog only. Compact fleet fire events use feed slots. The session supports one active gun battery layout across its fleet. Use matching builds. Full network store replication remains separate work.

The migration retained five missiles, two bombs, three firing shell profiles, one calibration payload and one flare. The Windows build packaged all twelve plus Twin203. The original launch order and compatibility were checked for 16 S-70 cells and 10 aircraft stations. These checks cover configuration. Live firing and network replay remain unverified.
