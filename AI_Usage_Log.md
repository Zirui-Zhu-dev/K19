# K19 — AI usage log

## Student work

The team drafted the Godot project and its playable scenes. A team member deployed the model and the inference environment. The Godot project owns movement, collisions, inventory, story triggers and door transitions.

## Tools and assets

- Gemini generated the initial reference images. A teammate used Gemini to explore corridor choices, a hospital flashback and branching consequences before refining the reference images. The team specified that interactions should occur at key nodes and that hands should use 2D sprite sequences. The two ward views show a hospital bed and a desk facing a wooden door, then a steel hatch in the same room. The cabin view shows a central aisle between bunks and a seated sailor.
- ChatGPT and Codex assisted with integration code, debugging, tests, performance analysis, report drafting, translation and demonstration preparation. The implementation tasks included mapping Godot camera poses to model coordinates, asynchronous prefetch and preserving a single image source for moving characters.
- LingBot-World 2.0 Small (1.3B causal-fast) produced the banked observations and online video blocks. Runtime text conditioning is in `LingBot/server.py`. The cabin prompt asks for straight travel down a clear central aisle, one stationary sailor seated on the left and a closed hatch at the far end. No language model decides story progression.

## Engineering issues

- Story sequences without duration failed to emit completion events. Restore their timing and verify both forward and reverse routes.
- Blending a static reference with a moving frame could duplicate the sailor. Sample one color frame for the moving region and compensate motion with backward flow.
- The square opening and the early exit interaction disagreed with the intended hatch. Use rounded geometry and restrict the second exit trigger. Test an early key press as well as a press close to the handwheel.

## Reference-image prompt summaries

These are English summaries of project-specific requests from the shared design conversation, not verbatim quotes.

- Ward: show a hospital room from the patient's viewpoint. For the standing view, keep the environment and turn the single door into a submarine hatch. Remove the hand and counter from the background.
- Cabin: place a door at the far end of the crew quarters. Keep the sailors' faces indistinct.
- Props and gesture studies: use an open right hand extending from a naval uniform sleeve on a transparent background. Explore the left hand holding a Geiger counter. These were design studies, not a list of implemented interactions.
- Other reference studies covered a command room with radio equipment, a central reactor aisle and a memorial scene. The first demonstration covered the ward and crew quarters.

The team retained editorial control over the scenario, selected the key interactions and drafted the Godot scenes. The model deployment was carried out by a team member. The integration fixes above involved coding assistance.

## Four-ending extension

LingBot-World generated the subsequent cabin and branch sequences. The camera tracks and scene prompts for the branch clips are in LingBot/branches.py. They cover the returning repair crew, the sailor in the bunk room, the ward, the memorial vault and the launch console. The offline game uses the compressed sequences and computes optical flow locally.

Coding assistance continued during implementation and testing of asynchronous prefetch, movement-based sampling, projection of the hatch and surrounding walls, and the separate projection of the sailor in the vault. Tests included stopping, reversing, returning to the same position and opening a door without displacing the player. Godot still determines the route and the ending.
