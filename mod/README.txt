More Bridges 1.0.0

Install this ZIP through Unity Mod Manager. More Bridges uses the mod ID
and install folder More_Bridges. Disable Bridge Workshop and any earlier
Better Bridges build before enabling More Bridges. UMM saves settings
separately for each mod. Stop the Trestle Workshop map test if it is running.

Open More Bridges settings in Unity Mod Manager and choose a bridge type.
SM Bridge 04 now stops at the stock stone span boundary before the turnout.
FM Bridge 03 uses a graded terrain embankment under the turnout. The mod
raises the loaded terrain and its collider and shows the embankment with
the game's terrain material.
Original DV Bridges restores stock scenery and ballast. Wooden Trestle,
Steel Deck Girder, Through Truss, Deck Truss, Wooden Covered, and Precast Concrete apply the selected
style to all mapped sites. Custom Bridges shows three columns of bridge
names and their adjacent dropdowns. Choose a style for each entry, then
select Save Custom Bridges to apply and keep
that mix. Randomize Bridges gives every bridge a random style from the
seven options. Save Custom Bridges applies the randomized choices.
Load Custom Bridges restores the saved choices and discards
unsaved edits. The mix is saved
separately from the global bridge type. Changes apply while the game is
running. Disabling the mod also restores stock bridge scenery and ballast.

Use Walkways to select none, one side, or both sides on timber, steel girder,
through-truss and deck-truss replacements. These optional walkways require a bridge at least
100 m long. Precast Concrete Bridges retain ballast and always include
cast-in walkways on both sides, including on short spans. Lower concrete
fascias cover the sides of the ballast. Their piers use the seamless grey
concrete pavement texture. Raised edges
stop before the marked turnout.

Deck Truss Bridges place blue Warren trusses below the rails on tapered
masonry piers. The lower chords and optional old-wood walkway dip together.
The walkway runs between pier caps, outside the stock trackbed, with the
boards running across the walk. At each end, a lower landing turns inward
to timber stairs that climb alongside the track to an upper landing.
The stairs extend to the outside edge of the walkway.
A continuous concrete retaining wall runs under the stairs and ties.
SM Bridge 04 uses the original Derail Valley stone abutment extended under
the turnout in every bridge mode. Each Deck Truss stair flight has one
sloped collider that overlaps the two flat landing colliders.
Spans over lower tracks use shallower trusses when needed for clearance.

Wooden Covered Bridges have an 8 m portal clearance above the rails.
Weathered red vertical siding sits below open lattice vents, with exposed
timber framing, red vertical gable boards, three-board jambs at both chamfered
portals, a walkable gable roof and piers with a repeating fieldstone texture.
The interior crossbeams and lattice end behind the painted portal faces.
The timber floor is part of the enclosure. At the marked turnout on
FM Bridge 03, the covered structure ends before the switch.

Through Truss is available for all mapped sites under Custom Bridges.
Longer spans have inclined end posts, polygonal upper chords, Pratt diagonals
and laced verticals. Straight spans turn at rounded concrete piers. The grey concrete texture repeats
every 3.30 m vertically and wraps in whole repeats around each pier. Top
cross-bracing clears 8 m above the rail, and the opening accounts for the track's curve.
The optional truss walkways use lengthwise wood decking. Lower-track openings are kept
free of piers.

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
At Map Bridge 04, the replacement ends at the original stone approach.
The top handrail grain runs along the timber spans. Timber walkways map the full wood.png image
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
