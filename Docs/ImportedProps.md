# Imported shop props

Imported the food collection, confectionery shelf, metal shelf and cardboard delivery box download archives into the project. The sized shelves and sample products are now placed in MainGame under the Shop Display group.

| Folder | Contents |
| --- | --- |
| Assets/Models/Props | Four source FBX files, grouped by pack |
| Assets/Textures/Props | Original textures plus generated URP metallic/smoothness maps |
| Assets/Materials/Props | 25 external URP/Lit materials |
| Assets/Prefabs/Props/FoodCollection | Complete collection plus 40 individual product prefabs |
| Assets/Prefabs/Props/ConfectioneryShelf | Complete stocked shelf, empty shelf, and 14 unique product prefabs |
| Assets/Prefabs/Props/MetalShelf | Textured metal shelf prefab |

Split product prefabs have bottom-center pivots. The confectionery shelf is 2 m tall and its snack products are 9-25 cm tall; already plausible food and metal-shelf sizes are retained. See PropDimensions.md for measured dimensions. Source models remain intact. Delivery cartons are approximately 35 cm wide, 17.5 cm tall and 17.3 cm deep. Small clearances avoid package overlap; carton stacks are supported by the box below. No colliders or pickup mechanics were added. Shop Display contains the stocked confectionery shelf and a metal shelf with 72 delivery boxes across five measured trays, plus 302 food packages on the food shelf with one type per tray.

The editor-only DownloadedPropsSetup tool provides manual setup and verification commands under NeighbourhoodMart. It does not run automatically. Verification checks prefab meshes, URP materials and texture references, plus the renamed player and camera component links in MainGame.

Player scripts are PlayerController.cs and CameraFollowTarget.cs. Their original meta GUIDs were preserved during the rename, so existing scene and prefab references stay linked.

DeliveryBox.prefab now uses a derived four-flap animated visual and BoxAnimation. The original static renderer is retained but disabled. See BoxAnimation.md for the test controls and animation workflow.
