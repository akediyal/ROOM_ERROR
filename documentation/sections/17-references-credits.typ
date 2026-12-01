#import "../style.typ": *

= References and Asset Credits <refs>

== References

#{
  set text(size: 9.5pt)
  bibliography("../references.bib", title: none, full: true)
}

== Asset credits

- *3D models, textures, icons, UI graphics and sounds* were created procedurally by the game's own code (`FurnitureBuilder`, `MeshKit`, `Sprites`, `Sfx` and the setup script that draws the app icon). No third-party art or audio is included.
- *Font:* Unity's built-in `LegacyRuntime` font, shipped with the engine.
- *Unity packages:* AR Foundation, Google ARCore XR Plug-in, Universal Render Pipeline, Input System, uGUI and Unity Test Framework, used under the Unity Companion License.
- *University logo:* the UPES logo on the cover is used for identification of the submitting institution.
- *This report* was typeset with Typst @typst using the Libertinus Serif and Segoe UI typefaces.
