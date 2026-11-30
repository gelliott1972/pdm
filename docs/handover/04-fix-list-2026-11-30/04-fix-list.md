# The three 04 screens: modelling faults to fix

30 Nov 2026. Found by checking the 3D files exported from SOLIDWORKS on 29 Nov for A-04, B-04 and C-04. Each check
looks for steel overlapping steel and for bolts with no hole.

These faults are all in the model only. None of them changes the design. They are fixed in the same job as the new
anchors and grout under the K-beam landing plates, which you've already agreed. Nothing is changed until that job
starts.

Left and right are as the model's own axes run. I haven't checked them against the drawing views, so where it
matters, the part names in brackets let you find each place in SOLIDWORKS.

In the pictures, the parts that matter are coloured and named in the key under each picture. **Red is where two parts
overlap.** Everything else is light grey.

| No. | What's wrong | Screens | What the fix changes |
| --- | --- | --- | --- |
| 1 | At one K-beam joint, the beam's end cap sits inside its end plate, leaving a 5 mm gap between the two end plates | B-04, C-04 | One end plate (and on B-04 its bolts) moves 5 mm. No part changes shape |
| 2 | Thermal-expansion bolts go through solid beam wall: the beam has no holes for them | B-04, C-04 | Holes added to those K-beams. Each beam belongs to one screen only |
| 3 | At the leg brackets, the bolt set runs into the steel block it fastens to | A-04, B-04, C-04 | The bolt set moves to line up with the block's holes. The block is shared with other screens, so it is not touched |
| 4 | Where the K-beam bolts down onto the 40x40 tube, the nut and washer sit inside the tube wall | A-04, B-04, C-04 | The bolt set moves clear of the tube (see below) |
| 5 | A 40x40 tube's end cap sits 5 mm inside the post it meets | A-04 | The tube moves (or is shortened) by 5 mm |
| 6 | Two tie bolts cut into the edge of a bracket block | A-04 | The tie-bolt set moves to clear the block |
| 7 | A question, not a fault: one bottom tube is 3.5 mm shorter on C-04 than on A-04 | C-04 | Nothing, unless you say so |

---

## 1. K-beam end cap inside the end plate (B-04 and C-04)

**What:** Where two K-beam sections are bolted end to end, each beam has a 5 mm end cap. On one side of the joint the
cap sits inside the end plate instead of behind it, so the two steel pieces overlap (red). That leaves a 5 mm gap
between the two end plates, where they should bolt face to face.

**Where:**
- B-04: the K-beam joint about 3.0 m in from the screen's left-hand end.
- C-04: the joint about 2.2 m in from the right-hand end.

These distances were measured in the model. I haven't matched them to drawing grid lines.

**Fix:**
- Move the end plate 5 mm outwards so it sits on the cap and meets the other plate.
- On B-04, the bolts at that joint move 5 mm with it.
- No part changes shape. It's a change of position inside each screen's own K-beam assembly.

**In SOLIDWORKS:**
- B-04: the end plate (08X04-PLP-01, copy 2) inside the K-beam assembly 08B04-KBA-02.
- C-04: the same plate inside 08C04-KBA-05.

![B-04 splice](1-B04-kbeam-splice.png)
![C-04 splice](1-C04-kbeam-splice.png)

## 2. Thermal-expansion bolts with no holes in the beam (B-04 and C-04)

**What:** The bolts that let the K-beam slide as it heats and cools pass through solid beam wall: the beam has no hole
or slot there. Red shows where each bolt goes through steel.

**Where:**
- C-04: two places. One is where the K-beam lands, about 4.7 m in from the left-hand end. The other is near the left-hand end.
- B-04: one place, near the left-hand end.

**Fix:**
- Cut the holes or slots in those K-beams to suit the bolts, the same as on the beams that already have them.
- Each of these beams belongs to one screen only, so no other screen changes.

**In SOLIDWORKS:**
- C-04: 08C04-KBP-04 and 08C04-KBP-01.
- B-04: 08B04-KBP-01.
- These are the K-beam weldments inside each screen's K-beam assemblies.

![C-04 thermal bolts](2-C04-thermal-bolts.png)
![C-04 thermal bolts, second place](2-C04-thermal-bolts-b.png)
![B-04 thermal bolt](2-B04-shs-thermal-bolt.png)

## 3. Leg-bracket bolts running into the steel block (A-04, B-04 and C-04)

**What:** At the bracket where a side frame joins the leg, one bolt set is off line with the holes in the steel block
it fastens. The bolts and nuts cut into the block (blue) and the plate (green).

**Where:** the same bracket on all three screens: near the right-hand end, about 2.3 m below the K-beam.

**Fix:**
- Move the bolt set so it lines up with the block's holes.
- The block is a standard part used across many screens, so it is not edited.

**In SOLIDWORKS:** the bolt set MDL-SPLICE-JOINT-GNRIC, against the block GNRIC-MSW-01 in the side frame SFA-5B.

![A-04 bracket bolts](3-A04-gnric-splice.png)

## 4. K-beam bolt nut inside the 40x40 tube wall (A-04, B-04 and C-04)

**What:** Where the K-beam is bolted down onto a 40x40 tube, the nut and washer under the plate sit inside the tube's
top wall (red).

**Where:**
- One joint on each screen: near the right-hand end, just below the K-beam.
- On B-04 there's a second joint like it, plus the same nut touching a bracket plate.

**Fix:**
- Move the bolt set so the nut and washer sit clear of the tube.
- The tube stays where it is.
- I'll confirm the exact move in SOLIDWORKS before changing anything.

**In SOLIDWORKS:** the bolt set MDL-LS-08X-04-K-BEAM-INTERFACE-BOLTS-08X04, against the tube 08X04-LMW-40X40.

![A-04 interface bolts](4-A04-interface-bolts.png)

## 5. Tube end cap inside the post (A-04 only)

**What:** A 40x40 tube runs into a post, and its end cap sits 5 mm inside the post instead of against its face (red).

**Where:** A-04, about 2.3 m in from the left-hand end, just below the K-beam.

**Fix:** move the tube back 5 mm, or shorten it by 5 mm, so the cap sits on the post face. The post doesn't change.

**In SOLIDWORKS:** tube 08X04-LMW-40X40 against post 08X04-HBW-06, inside that side frame.

![A-04 tube into post](5-A04-hbw06-tube.png)

## 6. Tie bolts cutting the bracket block edge (A-04 only)

**What:** A pair of tie bolts passes so close to a bracket block that the bolt shanks cut into its edge (red).

**Where:** A-04, about 2.2 m in from the left-hand end and about 1.1 m below the K-beam; the same again in the next frame along.

**Fix:** move the tie-bolt set clear of the block. The block is a standard part and is not edited.

**In SOLIDWORKS:** MDL-80X40-TIE-BOLTS-GNRIC (copies 4 and 6) against GNRIC-MSW-01.

![A-04 tie bolts](6-A04-tie-bolts.png)

## 7. Question: one bottom tube is 3.5 mm shorter on C-04 (C-04)

**What:** The bottom tube that runs front to back at the end of the screen is 1243.5 long on A-04 and 1240 on C-04.
- Both tubes start in the same place at the front.
- At the back, each butts into a slotted plate on the next frame. On C-04 that plate sits 3.5 mm further forward than on A-04, and the tube is 3.5 mm shorter to match.
- Neither screen has an overlap or a gap.

**Where:**
- A-04: the left-hand end.
- C-04: the right-hand end (the mirror of A-04).

**What it means:** the two screens are built slightly differently at that frame. On C-04 the slotted plate belongs to
a different part (08C04-SFP-02) than on A-04 (08A04-HBW-02). The 3.5 mm follows from that.

**Options:**
- Leave it. Nothing clashes, and nothing changes. This is my recommendation.
- Make C-04 match A-04: move that frame's plate back 3.5 mm and lengthen the tube to 1243.5. That's about 30 min in
  SOLIDWORKS, inside the 04 job.

**In SOLIDWORKS:** 08C04-HBW-01 inside 08C04-SFA-01, and 08A04-HBW-01 inside 08A04-SFA-01.

![A-04 bottom tube](7-A04-hbw01.png)
![C-04 bottom tube](7-C04-hbw01.png)
