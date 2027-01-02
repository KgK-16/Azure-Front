# Combat audio

## Flight audio

[FlightAudioBridge](../Assets/AzureFront/Lab/FlightAudioBridge.cs) selects one engine for each jet, including formation peers. Propeller aircraft and training targets have no jet layer. Only the s70 vehicle uses Heavy. The shared missile path checks OrdnanceKind.Missile and Exhaust, so ejection and main ignition remain separate. Burning out starts Stop. Destruction clears the loop without inventing a burnout. The remote estimate has [protocol limits](Areas/09.md).

[FlightMix](../Assets/AzureFront/Audio/Runtime/Flight/FlightMix.cs) keeps 1024 identity slots, up to 2048 ordered edges and 24 near candidates. Far sources above 6500 m rotate through eight groups. At most 50 of the shared 64 voices may be held by flight playback. Passes and transitions yield earlier. Virtual loops retain phase. Start and Stop use frozen positions, inclusive 6000 m range and 343 m/s propagation. An off command still retires the motor outside the cutoff. The mixer path is Effects / Engines.

Jet aspect interpolates front, side and rear filter targets with a 75 ms time constant. Thrust sets pitch from 0.68 + 0.32 times normalized power with a 0.15 idle floor. The front cone fades above Mach one. Camera-relative closest approach chooses a single stereo scene, with the original anchor, swapped channels for opposite travel and no automatic Doppler. The crossing test uses the previous segment. Movement of the camera alone cannot trigger a pass. Unstable approaches fall back to the spatial engine. Coast is limited to a close unpowered missile after cutoff. Selection thresholds and the near-source budget are presentation choices.

## Weapon audio

[Interface](Areas/07.md) · [Effects](Areas/08.md) · [Builds](Areas/10.md)

## Authoring

[WeaponSetup](../Assets/AzureFront/Audio/Editor/WeaponSetup.cs) imports 48 kHz, 24-bit FLAC masters without gain normalization or channel conversion. Trials use preloaded Decompress On Load, PCM Attack and Brake, Vorbis quality 0.85 otherwise. The build validator checks Standalone overrides, channel counts, loop sample counts, gain, bindings and mixer parameters. Use Tools / Azure Front / Audio in Unity to update the profiles. Preserve existing GUIDs. Listen files, the offline manifest and the audition player are excluded.

The battery descriptor supplies mainCue and defenceCue. Each ID resolves a Resources/Cues binding to a WeaponCue asset. Create one binding named after the stable ID for new content. Add actual events before attaching an entirely new weapon type. Do not select by projectile, object name or clip index. AF-20 fires its fixed gun in solo play. CombatAudioBridge routes aircraft Fired events to weapons.air.burst. Recon has no fixed gun.

| ID | Recording | Layers |
| --- | --- | --- |
| weapons.naval.203.shot | 06 | Main, Mechanism, Reflections at one DSP start. Omit silent mechanism at 500 m and beyond. |
| weapons.ciws.burst | 01 | Attack at 0.50, Body, Drive, Brake, Tail |
| weapons.air.burst | 01 | Same roles with the supplied aircraft recordings |

Attack gain applies once. Loops use pitch 1 and 192000 samples per channel. Twin203 currently fires at up to 3000 rounds/min before pauses. The recording represents about 4500. Keep game cadence unchanged pending a matching recording.

## Runtime

[CombatAudioBridge](../Assets/AzureFront/Lab/CombatAudioBridge.cs) receives source ticks, owners and mount numbers. The client owns the listener, bus preferences and match bank. The simulation owns no Unity audio objects. The active battery permits at most one round from a given mount in a tick. The bridge deduplicates by generation, owner, mount and tick within its battle lifetime. Add an ordinal before allowing multiple simultaneous shots per mount. Unknown late listener poses fall back to the current camera. Guest and recording playback share the existing filtered event codec.

[AudioTimeline](../Assets/AzureFront/Audio/Runtime/AudioTimeline.cs) stores up to 2048 pending shots and 2048 series. An accepted shot fixes its position and distance at emission. The inclusive trial range is 6000 m, propagation speed is 343 m/s and the scheduling horizon is 55 ms. Begin and cutoff use the same delay for a burst. The gap estimate is the larger of 2.5 firing intervals and two simulation ticks. CIWS uses 50 ms, Air about 83 ms. A virtual series retains its onset. Drive enters below 425 m and leaves above 490 m. These are trial policies. A new burst ducks the previous tail and fades the brake. The release gains depend on duration.

[VoicePool](../Assets/AzureFront/Audio/Runtime/VoicePool.cs) preallocates 64 slots with four protected for centered warnings and speech, and two for high priority transitions. A lease identifies the exact slot generation. Physical voices use one distance curve, zero Doppler, no added reverb and a line-of-sight attenuation factor of 0.55 on blocked paths. The filter uses device-rate second-order low pass, timed envelopes and the reference mix points. OutputGuard limits coincident peaks above 0.8 while retaining relative channel levels. The Front mixer has Music, Interface, Effects and Voice faders. Effects contains Weapons, Reflections, Engines and Environment. Levels migrate from the previous master preference. Music, speech and ambience have no supplied recordings.

## Limits

Flight loops cover jets, S-70 and powered missiles. Propeller sound, gun projectile flybys and recorded warning speech are outside this set. Verify stereo placement, loop transitions, burst timing and voice pressure on the intended device before tuning final levels.
