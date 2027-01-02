# SP2 designer geometry

Use the author's named XML revision. A suffix such as Finished is a selection convention. No automatic prototype ranking or background geometry capture runs. The installed recorder adds a separate -afGeometry mode. Normal launches retain their recorder behavior. Export alone leaves AF resources unchanged. The separate [AF-20 bake](Seablaze.md) writes its model and flight resources.

## Export

On the tested Windows machine close SimplePlanes 2 first. From the project root in PowerShell run

```powershell
./Tools/SP2/Export.ps1 -Craft "$env:USERPROFILE/AppData/LocalLow/Jundroo/SimplePlanes 2/Crafts/XFA Seablade 6.1.xml"
```

For another named craft use its exact XML path. The default destination is a unique folder under Logs/Geometry. The script accepts -Game, -Blender and -Destination. To rebuild the installed recorder from the project, run Tools/SP2/Build.ps1 then Tools/SP2/Install.ps1. The converter needs Blender 5.3 with its bundled NumPy. To reprocess an existing capture run Blender in background mode with --factory-startup --python-exit-code 1 --python Tools/SP2/Convert.py -- followed by the capture directory.

SP2 opens the designer using its editor snapshot. The wrapper backs up both __editor__.xml and its .bak file, stages the selected XML, restores both after exit and checks hashes. Allow it to finish before launching another instance. After a hard interruption inspect the printed directory's backup folder with SP2 closed. That backup and game.log are local working files. Do not distribute them with a model.

## Data flow

GeometryExport.cs reads the assembled designer aircraft after scene loading. It captures the actual MeshFilter vertex positions, triangle order and vertex normals for active readable generated surfaces. It independently reads JFuselageScript.ReadFinalMesh, compares indexed positions and normals where available and uses rendered normals when they differ. This is a static designer pose. It does not evaluate arbitrary vertex shaders, bake animation or build gameplay rigs.

Convert.py retains individual part pivots, submesh boundaries and split corner normals. It switches handedness, reverses winding and inverse-transposes normals. Repeated coincident faces receive distinct indices. The Blender model uses meters, X right, Y forward and Z up. The glTF model uses X right, Y up and negative Z forward. The original XML, geometry.bin and geometry.json retain source identity, grouping and the capture record. verification.json compares each emitted GLB triangle corner with its source. Import-time thresholds are 0.1 mm and 0.1 degree for valid normals. These thresholds check format conversion only.

Generated fuselages, wings, control surfaces, window surfaces and gear bay panels are supported. Window cutters may have no independent visible mesh. Stock prefabs including engine hardware, gear legs, wheels, seat, pylons and weapon hardware retain named anchors. Their oriented bounds are hidden Blender helpers in collection 07 where available. No game textures or stock mesh library is bundled. Paint previews use XML palette approximations. The cockpit glass is opaque in the workbench preview. This is a source model for AF finishing, without custom replacement hardware, UV work or rigging.

## Verified baseline

XFA Seablade 6.1, XML SHA-256 708ea039ed024e35d8ea9ae362b4672fab96c426948262e34b07da71c62a537a. All 111 part anchors were recovered. There are 53 visible meshes from 47 parts, comprising 24 fuselage pieces, eight wings, eight controls, two visible window elements and five gear bay parts. All 24 native fuselage triangle position sets matched their renderer counterparts. Part 57 had differing normals. The rendered version was retained. Part 7 converges to a point where the simplified AF resource ends in a 0.30 m flat face.

The export excluded 47 zero-area or numerically collapsed faces and repaired 48 invalid corner normals with geometric normals. The resulting 11,671 triangles have 35,013 corners. Maximum position error was 1.19e-7 m or less and maximum valid-normal error was below 0.000003 degrees in GLB readback. A fresh Blender 5.3 import preserved all 53 mesh objects with custom normals and all 11,671 triangles. The full-airframe and nose previews were inspected. Both editor files matched the backup hashes. This verifies one revision only. Check geometry.json and audit.txt when using new part types or a new SP2 release.
