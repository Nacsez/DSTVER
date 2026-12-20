# DSTVER feature gallery

[Overview](../README.md) · [Technical guide](TECHNICAL_GUIDE.md) · [Windows releases](https://github.com/Nacsez/DSTVER/releases)

Select a picture to open the full-size spotlight. These examples use demonstration parts in DSTVER 1.0.0.

## Find the right parts

| Start with the drawing | Switch job folders |
| --- | --- |
| ![A 15-row parts table followed by three selected matches for drawing D-106.](media/spotlights/02-parts.png) | ![The Parts List alias menu offers Assembly 04 and Plate details.](media/spotlights/03-folders.png) |
| Press Ctrl+L. Type part of a drawing number under Drawing Identification, then select the matching rows. | Use + to save a shortcut. Turn on Use Alias to browse it. Uncheck it to return to the default folder. |

| Choose the columns you use | Keep the drawing in sight |
| --- | --- |
| ![The Columns menu opens over a table of steel grades, quantities and dimensions.](media/spotlights/04-columns.png) | ![Two drawing groups appear at left while a 76 mm plate bore is highlighted in the viewport.](media/spotlights/05-group.png) |
| Drag column headers into order, then choose Use Best Fit. The layout is remembered between sessions. | Use Group By in Workspace Parts. Pick a plate in one group and an angle in the next to compare their details. |

## Inspect the NC1 source in 3D

| Which hole is line 30? | Bring the bore closer |
| --- | --- |
| ![The middle hole on a channel glows turquoise beside NC1 line 30.](media/spotlights/01-source.png) | ![A plate with a turquoise ring followed by a close view of the selected bore and its NC1 row.](media/spotlights/09-frame.png) |
| Choose Frame feature to get a closer look without losing the source row. | Use Reset View to fit the complete part again. |

| Trace a slot around the flange | Check both legs of an angle |
| --- | --- |
| ![A slot on the upper flange has a turquoise outline beside the selected IK block.](media/spotlights/08-slot.png) | ![A metal angle with four bores on each leg viewed from above.](media/spotlights/10-angle.png) |
| Select a coordinate row for a closer look at a point or edge. Rotate the part to see the other face. | Drag with the left mouse button to rotate. Scroll to zoom, or use Faces for a standard view. |

## Compare views and share a detail

| One part. Four views | Edges on. Edges off |
| --- | --- |
| ![Four matching views of one channel show translucent blue, grey, coloured faces and a metallic finish.](media/spotlights/06-render.png) | ![Identical metal views with yellow contour lines enabled at left and hidden at right.](media/spotlights/07-edges.png) |
| Use Ctrl+1 through Ctrl+4 to change Render Mode. The part and its dimensions stay the same. | Ctrl+H toggles contour lines independently of the surface style. Holes and slots remain in the model. |

| Send the exact hole you mean | Open the model in FreeCAD |
| --- | --- |
| ![An exported viewport picture shows the highlighted centre bore on a steel channel.](media/spotlights/11-picture.png) | ![FreeCAD views show the same channel imported from STEP in blue and STL in orange.](media/spotlights/12-handoff.png) |
| Check Include highlighted feature in picture. Press F12 and choose PNG, JPEG or BMP. | Both files measured 480 × 160 × 80 mm. Colours were applied in FreeCAD. Use millimetres when opening STL. |

## Export a batch and find commands

| Pick the folder once | Give each file a useful name |
| --- | --- |
| ![A STEP dialog says three of three parts are ready and existing files are kept.](media/spotlights/13-batch.png) | ![The Export settings show editable naming patterns and their supported fields.](media/spotlights/14-names.png) |
| A repeated batch gets unique file names. Open Details after the export to check each result. | Try {DRAWING}_{PIECE} to put the drawing and mark together. DSTVER adds the model suffix and extension. |

| Find the export commands | Help at the workstation |
| --- | --- |
| ![Command Search returns STEP, STL and Screenshot with their keyboard shortcuts.](media/spotlights/15-commands.png) | ![The offline Help home page shows the article tree and steps for inspecting a first part.](media/spotlights/16-guide.png) |
| Choose Screenshot, Export STL or Export STEP. Press Enter to run the selected command. | Try searching for “highlight a hole” or open the DSTV block guide for the meaning of AK, IK and BO. |
