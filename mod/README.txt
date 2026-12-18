More Bridges 0.5.0

Install this ZIP through Unity Mod Manager. Version 0.5.0 uses the mod ID
and install folder More_Bridges. If an earlier build is installed, disable
it before enabling this one. UMM saves settings separately for the new ID.
Stop the Trestle Workshop map test if it is running.

Open More Bridges settings in Unity Mod Manager and choose a bridge type.
Original DV Bridges restores stock scenery and ballast. Wooden Trestle
Bridges and Steel Deck Girder Bridges apply the selected style to all
mapped sites. Custom Bridges shows three columns of bridge names and
their adjacent dropdowns. Choose Original DV, Trestle Bridge, or Girder
Bridge for each entry, then select Save Custom Bridges to apply and keep
that mix. Load Custom Bridges restores the saved choices and discards
unsaved edits. The mix is saved
separately from the global bridge type. Changes apply while the game is
running. Disabling the mod also restores stock bridge scenery and ballast.

The release includes 128 mapped bridges. The active replacement gets a detailed
model and up to ten other replacements load in simplified form within 1.2 km.
Bridge names use yard codes. Existing numbered yard names are retained and
other sites are numbered under their nearest mapped yard. The former names
remain in review logs and compatibility checks. Map Bridge 04 is FM Bridge 03
and Map Bridge 05 is GF Bridge 01.
Each site gets one aluminum plate on the third stock tie from its mapped end.
The plate appears when the nearby sleepers load, including in Original DV mode.
Walking, running, and crouching on replacements use Derail Valley's wood
footsteps for trestles and a quieter metal footstep for steel girder bridges.
Steel bridges use riveted deck girders on braced towers with recessed floor
beams. The girders, towers, and walkway supports use the dirty metal texture.
Steel walkways have lengthwise wood decking and painted metal railings.
Steel spans allow for lower tracks at Map Bridges 04 and 05 and OWN Bridge 01.
At Map Bridge 04, the walkway stops before the turnout. The steel bridge
has a short abutment at the bank. Replacements hide the turnout's own
ballast mesh under the switch.
Every bridge longer than 100 m has a right-side access walkway with an
outer railing. Existing shorter walkways are retained. The top handrail
grain runs along the timber spans. Timber walkways map the full wood.png image
across its width and repeats it every 1.4 m along the deck.
Other timber members use eleven wood grains assigned consistently by piece.
The support poles and four under-tie stringers use the seamless weathered
wood. It repeats every 3 m lengthwise and wraps once around each section.
Stock spans and approaches on loaded replacements are masked together.
The mod prepares ballast from the loaded meshes before revealing the
detailed trestle and applying its stock masks together. It continues
to pick up ballast meshes that stream in later. It masks stock ballast on
the active span and preserves clipped approach ballast. Rails, ties, and existing collision
are preserved. The stone spans are matched against the shipped game scenery
and clipped independently of stock approach pieces. When several spans
share one stock mesh, the mod removes only the active bridge's triangles.

Player.log reports stone spans, approach masks, and ballast separately.
Ballast masks include the count of distance meshes.

When Double Track is active, Map Bridges 07, 08, 28, 32, 46, 48, 55, 56, 57, and 63
are skipped. The Wooden Trestle option for Map Bridge 05 uses the original Goods Factory trestle with
the lower-track clearance opening and access walkway.

Use Alt+F11 for Good or Alt+F12 for Check near a mapped bridge. Reviews append to the existing
TrestleWorkshop/map-test-review.tsv under the game's save data folder.

Locations without measured footings use the stock heightmap. Existing
scenery stays visible if the installed game mesh differs from the catalog.
