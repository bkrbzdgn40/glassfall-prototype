GLASSFALL M23 PRESENTATION PATCH - 2026-09-28

Latest authoritative change:
- Flow wet-glass MP4 is now the only glass/environment overlay source.
- Old blur/fog/streak sprite layers were removed.
- Background blur has 3 progression phases driven by the existing MicroRunController.
- See PATCH-NOTES-M23-WET-VIDEO-PROGRESSIVE-BLUR.txt before changing M23 background presentation.

============================================================

GLASSFALL HAND-OFF CONTEXT PACKAGE

Generated:
2026-09-28 22:01:19

Project root:
C:\Users\Bekir\Desktop\GlassfallPrototype\GlasfallPrototype


============================================================
CURRENT STAGE
============================================================

Core Feel Polish V1 is essentially complete.

Validated / integrated:
- core movement and native Physics2D collision
- mass and neutral droplet collection
- random neutral droplet spawning
- inverse split / re-merge
- CPU-authoritative wetness
- production wet trail visuals
- DirtyGlass gameplay and presentation
- collect / split / re-merge visual feedback
- minimum audio feedback
- subtle camera feedback


============================================================
NEXT RECOMMENDED MILESTONE
============================================================

External blind playtest build.

Do not add combat/cards/new core mechanics before validating whether
new players can understand and enjoy the current movement, mass,
wetness and inverse-split loop without developer explanation.


============================================================
CURRENT CORE IDENTITY
============================================================

Glassfall is a 2D top-down action-roguelike prototype built around
controllable water-droplet behavior.

Core identity:

- momentum / flow
- mass
- neutral droplet collection
- split / re-merge
- full inverse Primary/Mirror control
- self-created wet trails
- surface interaction

The project does NOT attempt real fluid simulation.

Design philosophy:

FLUID SIMULATION deÄŸil.
FLUID ILLUSION.


============================================================
IMPORTANT VALIDATED SYSTEMS
============================================================

- Custom arcade momentum movement
- Unity native Physics2D collision resolution
- Mass-dependent radius and movement
- Neutral droplet consumption
- Weighted random neutral droplet spawning
- CPU-authoritative WetnessGrid
- Distance-based wet trail deposition
- Wetness speed/drag modifiers
- Production wet trail presentation
- DirtyGlass gameplay modifiers
- DirtyGlass production presentation
- Full inverse Primary/Mirror controls
- Permanent split mass cost
- Safe split spawning
- Independent split-child physics
- Independent child wetness/surface/trails
- Automatic re-merge
- Momentum-weighted re-merge
- Mirrored initial split momentum
- Collect / split / re-merge visual feedback
- Minimum collect / split / re-merge audio
- Subtle camera feedback


============================================================
IMPORTANT ARCHITECTURAL RULES
============================================================

Wetness gameplay truth stays CPU-side.

Rendering/shaders are presentation-only.

Gameplay systems must not depend on:

- shaders
- audio
- camera feedback
- presentation pulses

Movement collision resolution stays on Unity native Physics2D.

The deprecated custom CollisionMotor2D architecture must not return.


============================================================
DEPRECATED DESIGN
============================================================

The old passive-child / 65-35 split concept is NOT authoritative.

Current design:

- split has a permanent cost
- remaining mass is split equally
- Primary receives input V
- Mirror receives input -V
- each child owns its own world/physics state
- automatic re-merge


============================================================
PACKAGE CONTENTS
============================================================

Included:

- Assets/Glassfall source files
- Unity scenes and prefabs
- shaders/material/config assets
- small runtime audio/art assets
- all .meta files
- ProjectSettings
- Packages manifest/lock
- zip.ps1
- Git branch/HEAD/status/log
- working-tree diff
- staged diff
- untracked-file list
- project tree
- C# source manifest
- runtime asset report


Runtime binary asset rule:

Files with supported runtime binary extensions are included only when
their individual size is <= 5 MB.

Large omitted runtime assets are listed in:

excluded-large-assets.txt

and:

runtime-asset-report.txt


============================================================
INTENTIONALLY EXCLUDED
============================================================

- Library
- Temp
- Logs
- Obj
- Build
- Builds
- UserSettings
- Unity cache/generated files
- runtime binary assets larger than 5 MB


============================================================
START HERE
============================================================

Before proposing code changes inspect:

1. HANDOFF-README.txt
2. git-context.txt
3. git-working-tree.diff
4. git-staged.diff
5. git-untracked-files.txt
6. source-manifest.txt
7. project-tree.txt
8. runtime-asset-report.txt
9. actual C# / scene / prefab files

If documentation and implementation disagree, the actual current
implementation and tested runtime behavior take priority.

Do not reset, clean, overwrite or discard the user's uncommitted work.

