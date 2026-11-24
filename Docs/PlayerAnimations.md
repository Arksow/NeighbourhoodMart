# Player animations

The six selected Mixamo animations are imported at 30 FPS as Humanoid clips.

- `Assets/Models/Player/Shopkeeper.fbx`: rigged character and looping Walk clip.
- `Assets/Animations/Player`: Idle, Jog, CarryJog, PickupShelf and PickupFloor FBX clips, plus Player.controller.
- `Assets/Prefabs/Player/Shopkeeper.prefab`: textured character with the controller assigned and root motion disabled. Drag this prefab into a scene to use it. WASD/arrows move and Shift jogs in MainGame. The follow camera tracks the player.

## Animator

The default Locomotion blend tree uses the float parameter `Speed`: 0 = idle, 1 = walk, 2 = jog. These are blend thresholds, not metres per second. PlayerController maps walking and jogging input to this range.

CarryJog, PickupShelf and PickupFloor are separate states ready for gameplay wiring. They currently have no automatic transitions. A script can use `Animator.CrossFade("CarryJog", 0.15f)` or the pickup state names, then return to Locomotion when appropriate. PickupFloor is the full long take; trim it to the desired action timing before connecting gameplay.

## Adding another Mixamo animation

1. Use the same uploaded character in Mixamo. Choose FBX for Unity, Without Skin, 30 FPS and no keyframe reduction. Enable In Place for movement clips.
2. Copy the FBX into Assets/Animations/Player.
3. Under Model, enable Preserve Hierarchy. This character's rig requires it for copied-avatar hierarchy matching.
4. Under Rig, choose Humanoid, Copy From Other Avatar, and the ShopkeeperAvatar from the character FBX. Apply.
5. Under Animation, name the clip. Enable Loop Time for idle/movement and leave it off for one-shot interactions. Bake root rotation and position into pose when scripted movement should control the character. Apply.
6. Add the clip to the Animator Controller and connect the required gameplay transitions.

The included Aislehaven > Set Up Player Animations menu configures and verifies these six known files only. It preserves existing controller/prefab assets while updating their known clip and material assignments. It does not run automatically.

## Verification

Unity compiled the setup script, created a valid Humanoid avatar, imported all six clips, checked the expected looping settings, and sampled changing hand/foot positions on the character for every clip. The latest detailed report is generated in Library/PlayerAnimationVerification.txt.

Texture: `Assets/Textures/Player/peopleColors.png`. Character material: `Assets/Materials/Player/Shopkeeper.mat`. Floor and boundary materials: `Assets/Materials/Environment`. Character colour texture comes from the original downloaded character archive. Material uses Universal Render Pipeline/Lit. Keep the original model's license and attribution requirements with your project.

## Test scene

Open Assets/Scenes/MainGame.unity, press Play and click the Game view. Use WASD or arrows to walk; hold Shift to jog. All controls come from `Assets/InputSystem_Actions.inputactions`, through PlayerInput on the player prefab (default map: Player). Gamepad movement uses the left stick; Sprint uses left stick press. The controller creates no bindings in code. The floor is 20 x 20 units with colliders and low boundary walls. The player uses CharacterController gravity and a follow camera; root motion is disabled. Walk/jog speed is editable on the player component. The on-screen test controls can be hidden with Show Test Controls in its Inspector.

Aislehaven > Set Up Player Movement Test can recreate the known setup if needed. Neither setup menu runs automatically. This is local movement; multiplayer and item interaction are not wired yet.

## Input for mechanics

Edit InputSystem_Actions in Unity to change bindings. Player/Move and Player/Sprint already drive locomotion. The Player Input component uses Invoke Unity Events; expand Events > Player to connect mechanic component methods to Interact, Attack, Next, Previous, and other existing actions. Interact is a Hold action (E / gamepad north button); connect a callback that checks context.performed to perform the interaction only after the hold completes. Sprint is left Shift / left stick press. Jump and Crouch remain available in the asset but have no gameplay implementation yet. No item pickup, checkout or other shop logic has been added.

For example, a mechanic callback can take `InputAction.CallbackContext context` and return immediately when `!context.performed`. Use PlayerInput.actions to access this player's action instance from another component when needed.

## Camera controls

The game is first person only. Horizontal mouse movement turns the player; vertical movement tilts the view. The camera follows the Humanoid head at eye height. The character mesh remains visible during play. There is no zoom or third-person mode.

W/S move forward and backward relative to the player; A/D strafe. Mouse look uses Player/Look in InputSystem_Actions. The camera script does not hide or lock the cursor and has no Escape/click cursor controls.
