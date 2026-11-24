# Delivery box pickup and centre dot

## Try it

1. Open MainGame and enter Play Mode. Click the Game view to give it keyboard focus.
2. Move with WASD and look with the mouse. Aim the small white centre dot at a delivery box within 2.5 metres. The bottom hint reads “Left click: pick up box”.
3. Left-click once. The box moves below the camera and opens its flaps. Only one box can be held.
4. Step away from the shelf or wall, then press F. The box closes and falls under gravity. Occupied drop positions are rejected.

The Interact and Drop actions are in InputSystem_Actions, Player map. Drop uses F on keyboard and the gamepad east button. Interact uses left click and the gamepad north button. Both actions respond immediately.

## What changed

PlayerInteraction is on Shopkeeper.prefab. It casts a ray from the centre of Main Camera, checks range and solid obstructions, and creates a Box Hold Anchor below the view at runtime. It does not modify movement or mouse look.

PickableBox is on DeliveryBox.prefab. Holding makes the Rigidbody kinematic and disables its body collider. Dropping restores collision and gravity, detaches the box, and calls BoxAnimation.Close(). BoxAnimation and the existing Animator remain responsible for the flaps.

Delivery boxes now have a 1 kg Rigidbody and a BoxCollider fitted to the original closed carton mesh. Flaps are visual animation and have no separate physics colliders. The metal shelf has static mesh collision so its real tray surfaces support cartons. The food display remains decorative.

Player HUD / Crosshair Dot is saved in MainGame. It uses Unity's built-in circular Knob sprite as a 5-pixel white dot, centred by its RectTransform anchors in a screen-space overlay Canvas. No download or external image dependency was needed. Resize it with Crosshair Dot > Rect Transform > Width / Height; change its colour in Image.

The embedded camera Model and NodeAttribute were removed from the working metal shelf FBX without re-exporting its geometry. A source backup is outside Assets in Art/Originals. Import Cameras remains disabled to prevent future imported cameras from taking over the Game view.

No gameplay script was removed. The Interact Hold requirement and embedded shelf camera were removed. Player-body visibility remains as configured. GameplayCursor now locks and hides the pointer whenever gameplay is focused, with no gameplay Escape shortcut to unlock it. Unity Editor itself reserves Escape to release Game-view capture; this editor behaviour is separate from the built game. Losing application focus or stopping Play Mode restores the desktop pointer.

## Verification

NeighbourhoodMart > Set Up Box Interaction And Crosshair explicitly configures shared prefabs and saves the active scene. The downloaded-props rebuild reapplies this setup after rebuilding animation.

In Play Mode, NeighbourhoodMart > Verify Box Pickup And Crosshair exercises the actual component with a virtual mouse and keyboard through a copy of InputSystem_Actions. It checks left-click pickup, F drop, held Transform and Rigidbody tracking across 90 moving and turning physics steps, animation requests, Rigidbody/collider state, floor settling, support for all 15 stocked cartons, rejected overlap and out-of-range attempts, centred circular dot, and one active camera. Report: Library/BoxInteractionVerification.txt.

NeighbourhoodMart > Verify Delivery Box Animation checks actual flap playback separately. This implementation is local single-player interaction; networking and transferring food from boxes to shelves are later mechanics.

## Carry movement and shelf capacity fix

Held boxes disable Rigidbody interpolation and explicitly synchronize their physics pose to the camera anchor after camera movement. Dropping restores the original interpolation setting. This prevents a previous physics pose from pulling the held box away while the player moves.

The metal shelf now has one row of three boxes on each of its five trays: 15 boxes total, with no vertical stacks. The editor arrangement and verification enforce this layout. Food shelf contents are unchanged.

Prepare Live Pickup Walk Test positions the player in front of a stocked box in Play Mode. Use real left click, WASD and F input; Library/LivePickupVerification.txt records pickup, movement, drop, carry-position error and cursor state across actual gameplay frames. These test positions are discarded when exiting Play Mode.

## Character carry animation

Left click picks up a box immediately and enters the carry state. The floor and shelf reaching animations and their movement pause have been removed from gameplay. The downloaded PickupFloor and PickupShelf source clips are retained as unused assets.

PlayerBoxAnimation keeps the arms in a carry pose while standing or walking, uses CarryJog when jogging, and fits both hands to the resized box using Humanoid IK. Dropping clears HoldingBox and returns to normal locomotion. BoxAnimation still opens the flaps on pickup and closes them on drop.

The shared carton is approximately 48 cm wide for three across each metal shelf tray. The source hierarchy is preserved during import so removing the embedded camera cannot collapse the shelf root and shift its mesh offsets.
