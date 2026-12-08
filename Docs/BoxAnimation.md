# Delivery box opening and closing

## Test it step by step

1. Open MainGame, enter Play Mode and order a carton from the stock terminal.
2. Select the delivered carton in the Hierarchy. Use the Scene view to inspect its animation.
3. In the Inspector, find the Box Animation component.
4. Tick Is Open to open the four flaps; untick it to close them.
5. Alternatively, use the component's context menu: Open Box or Close Box.

The animation lasts about 0.8 seconds. Opening moves the outer flaps first, then the inner flaps. Closing moves the inner flaps first. If the requested state changes mid-animation, the current sequence finishes before reversing.

## What was added and changed

- The source carton already had inner/outer flap faces joined into one mesh. A derived FBX separates the existing faces into Body, OuterFront, OuterBack, InnerLeft, and InnerRight objects with hinge pivots. All original faces and UVs were retained.
- The original downloaded DeliveryBox.fbx is intact. The editable derived source is Art/DeliveryBoxAnimated.blend.
- DeliveryBox.prefab retains its GUID, size and existing scene connections. Its old static renderer is disabled because AnimatedVisual replaces it; the original mesh is retained as a reference. The character renderer is unaffected.
- Four clips and DeliveryBox.controller live in Assets/Animations/Props/DeliveryBox. The Animator uses Closed, Opening, Open and Closing states and the IsOpen bool parameter.
- BoxAnimation.cs exposes Open(), Close() and Toggle(). PickableBox handles pickup, drop and physics separately; PlayerInteraction reads the existing Interact input action.

## How the script connects to the Animator

BoxAnimation changes the IsOpen bool on its own Animator. The controller handles transitions and playback. The clips rotate only the four flap transforms; they do not move the carton root or body. PickableBox now calls Open() when picked up and Close() when dropped.
