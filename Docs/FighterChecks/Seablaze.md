# AF-20 Seablaze transfer

[Fit data](SeablazeFit.json) · [Geometry export](Geometry.md) · [Recorder](Recorder.md)

## Source pairing

The 2027-01-01 20:31:49 local save has 146 parts including 22 decals. The last passive flight reports 124 parts, 11,673.82 L of fuel and seven lifting surfaces. All eight missile positions agree with the recorded body layout. The part difference equals the marking count. This is strong evidence for the pairing, though the recorder supplied no XML hash. Use the export digest in the fit record.

From the project root, export the named craft with Tools/SP2/Export.ps1 and an explicit absolute Destination. Keep source.xml, geometry.bin, geometry.json and audit.txt with the export. The bake requires NumPy and SciPy. It rewrites the AF-20 resources, its vehicle and two weapon definitions, two store meshes and the fit record. Preserve independent profile edits before rebaking.

~~~powershell
$r = "$env:USERPROFILE/AppData/LocalLow/Jundroo/SimplePlanes 2/FlightRecorder"
python -B Tools/SP2/Seablaze.py Authoring/AF20 "$r/20270101-172938-9260--2482730" "$r/20270101-172210-8343--2060762" "$r/20270101-164130-1683--4314232"
~~~

## Geometry

The designer stream contains 13,102 nondegenerate triangles. The AF bake rejects 1,608 text projector triangles identified by audit.txt or the local export’s SHA-256-bound projectors.json. It retains 11,494 source triangles with split normals. SeablazeDetails clips replacement lettering and shapes to the receivers, including the moving surfaces. The font is an original block approximation. The exported glass is glossy opaque. There is no detailed pilot interior. Stock hardware is represented by original geometry at captured bounds, including the launch racks, lights, cannon, nozzles, countermeasure covers and fins. Small fittings and missile details are simplified. Lights use an emissive finish.

The aircraft has two split ailerons, two stabilators, a single rudder, flaps and slats. Seven door leaves use the exported hinge frames and opening angles. Three legs follow wheel translation and quaternion keys with a twin nose wheel. Struts use procedural linkages. Deployed wheel centers and tire widths use measured bounds. The mechanism takes five seconds. The animation between keys and high-lift travel are approximations.

## Loadout and flight

Two BlazeIR and six BlazeAR stores use measured masses and positions. The AF Heat and Active profiles supply guidance and damage assumptions. Alternate loads retain simplified visuals. The fixed gun uses the AF APDS20 feed at 1,000 m/s with a 300-round magazine, 25 rounds/s, 20-round bursts and a half-second pause. Space fires in solo play. K launches selected stores.

The last flight contains 1,662 samples ending at 83.049 s. The fit uses 948 low lateral-rate samples. Mass is 18,020.76 kg from 22 recorded rigid bodies. The editor lists 18,162.41 kg. The flight takes precedence. The two supporting records have different loads (104 and 108 parts) and matching wing IDs and areas. Their independent maneuvers constrain pitch damping. Full-power speed bins combine the available thrust measurements. Drag uses the last flight where available and otherwise fills from supporting runs. Above 243.2 m/s the loaded aircraft has no direct measurement. Low-speed thrust, yaw, induced drag outside measured angles, fuel flow, spool and stalls remain estimates. AF uses direct keyboard control without FBW. Pilot response is separate.

The simplified longitudinal reconstruction has median absolute normal-load error 0.265 g and 90th percentile 0.495 g on the same fit subset. This measures reconstruction only. No independent validation of sustained turns or speed in AF.

## Inspection limits

RenderReview with -afFjord -afVehicle af20 -afRouteReview -afModelOnly captures three staged angles. Static views cannot establish dynamic gear clearance, landing response or combat performance. Raw Blender and GLB designer exports still include projector volumes. The game uses the filtered resource.
