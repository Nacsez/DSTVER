<h1 align="center"><img src="Resources/BrandIcons/preview/app-preview.light.png" width="44" alt=""> DSTVER</h1>

<p align="center">
  A free, open-source 3D viewer for NC1 and DSTV steel parts on Windows.
</p>

<p align="center">
  <a href="https://github.com/Nacsez/DSTVER/releases"><strong>Windows releases</strong></a> ·
  <a href="documentation/FEATURES.md">16 feature spotlights</a> ·
  <a href="documentation/TECHNICAL_GUIDE.md">Technical guide</a>
</p>

![DSTVER with the parts list on the left, the selected bore in turquoise and NC1 line 30 on the right](documentation/media/source.png)

**Which hole is line 30?** Select the line in the **DSTV** tab and the matching feature lights up in 3D.
Here it’s the 44 mm centre bore. Choose **Frame feature** for a closer look.

## Find the three parts on drawing D-106

Open **Parts List** with **Ctrl+L** and filter by drawing number. Select the three matches
to load them together. Save a folder alias to switch between jobs.

![Filtering 15 parts by drawing D-106 leaves three selected rows](documentation/media/parts.png)

## See the same cut four ways

Switch surface styles without moving the camera. Show contour lines to follow the edges of a slot,
then hide them to inspect the shaded faces.

![One channel at a fixed angle in four rendering modes](documentation/media/modes.png)

## Share a view or a model

Capture a picture with the selected feature highlighted, or export one part or a batch as STL
or faceted STEP. The models are intended for visual review and rough prototyping.

![The same channel opened in FreeCAD from faceted STEP in blue and STL in orange](documentation/media/exchange.png)

## Open your first part

1. Choose the offline installer or extract the portable ZIP from [Releases](https://github.com/Nacsez/DSTVER/releases).
   Both include the .NET runtime. You’ll need Windows x64 and an OpenGL 3.3 Core or newer graphics driver.
2. Drop an NC1 or DSTV file into the viewer. When the part shows **PROCESSED**, try selecting a hole or contour in the **DSTV** tab.
3. Press **Ctrl+K** to find a command or **F1** to open the offline manual.

[Browse all 16 spotlights](documentation/FEATURES.md) · [Build and test](documentation/TECHNICAL_GUIDE.md#build-and-test) · [Documentation](documentation/README.md) · [Contribute](CONTRIBUTING.md) · [Apache 2.0](LICENSE)
