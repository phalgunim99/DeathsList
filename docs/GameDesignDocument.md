# Game Design Document

## Overview

This is a first-person, one-night prison escape game where reading costs you time, and the game secretly tracks what you chose to read. It plays in about 35 to 45 minutes and fits a team of 6 working for 4 months in Unity.

The player is Adrian Vale, a man in prison for killing his wife Elena. He has one night to get out of HMP Blackridge before he disappears into the segregation unit. On the way, he finds out that his own signature helped a company make prisoners vanish.

| Item | Choice |
|---|---|
| Genre | Psychological thriller, document investigation, short stealth sections |
| View | First person, so the team needs no player model or body animation |
| Length | 35 to 45 minutes for one run, 5 levels |
| Platform | PC, keyboard and mouse, with gamepad support if time allows |
| Combat | None. Adrian can only hide, wait, read and run |
| Replay | 5 endings, based on a hidden reading score and one last answer |

**The central idea:** Adrian spent 11 years signing forms he never read. The game asks the player to do the same thing. It always lets you sign, skip and run. Then, at the very end, it asks Elena's question: *Did he know?*

**The four design rules:**

1. **Reading costs time.** The clock keeps running while you read, so every page is a risk.
2. **Sound is the map.** Doors, keys, boots and knocks tell you what is happening.
3. **Handwriting is a clue.** You learn who wrote each note by how it looks.
4. **The game never judges out loud.** It records what you did and shows you at the end.

**How to read this document:** facts about people, places and events come from the story. Anything marked *New idea* is added for the game, so the team can change it freely.

## World building

The world is a cold, rainy, British-style country where private companies run prisons and nobody checks the paperwork. The evil here is boring: forms, invoices and ticks in a ledger. As Elena says, "It's never a man with an envelope. It's a form."

### The two time periods

- **The past:** a Thursday night in Elena and Adrian's flat, 14 months before the escape.
- **The present:** one night at HMP Blackridge, from lock-up until just before sunrise.

### The night Elena died

This timeline is the main puzzle. The last column shows where the player finds each piece of proof.

| Time | What happened | Where the player finds it |
|---|---|---|
| About 6:00 p.m. | Elena messages her sister | Full phone log |
| 7:52 p.m. | The court says this was Elena's last phone activity | Case summary |
| 7:55 p.m. | Adrian leaves the flat after the argument | Case summary, Prologue |
| 8:32 p.m. | Fob 0117 opens the main entrance. The name is painted out | Door log |
| Shortly after 8:30 p.m. | A neighbour sees a man like Adrian enter the building | Neighbour statement, with its date and signature torn off |
| 8:47 p.m. | A call from Elena's phone to a Blackridge internal line rings for 40 seconds, with no answer | Full phone log |
| Near midnight | Adrian returns, finds her and dials 999 | Case summary, Chapter One |

### The scheme: one man, two bills

1. A prisoner is held at Blackridge, which is paid for each man it holds.
2. Corran Secure Transport moves him on paper to a place like Ashford Secure Hospital. Adrian signs the form.
3. The form comes back stamped *Received*, with a Ministry warrant number nobody checks.
4. Corran bills for the journey.
5. Blackridge keeps listing him in its monthly return, so he is still paid for there. He is presumably paid for at the other place too.
6. He goes to the segregation unit. His nightly ticks stop, and the next month his name is gone. There is no release, no transfer and no death record.

### Places

| Place | What it is | Mood and key details |
|---|---|---|
| The flat | Adrian and Elena's home | Burnt coffee, wet wool, rain, a flickering kitchen light, a window that acts like a mirror |
| HMP Blackridge | A contract prison run by a company | Every door has its own sound. Half of the east end is a building site |
| The cell | Adrian's narrow grey cell | A humming light over the door |
| Admin corridor | Offices at night | Warm, carpet cleaner smell, a records desk with a lamp, a mug and a board of hooks with keys |
| Holding room | Small waiting room with a steel door | No light of its own, one grey bar of light through a glass panel |
| Service corridor | Staff passage below the admin block | Pipes overhead, every second tube dead, so it runs in stripes of light and dark |
| Records annex | Long, low archive room | Cold, grey metal shelves, one desk lamp, "Nothing leaves here" written on the inside of the door |
| Kitchen and bakery | Where Adrian works evenings | Grease and bleach, the baker's radio, a back door propped open with a crate |
| Service yard | Wet concrete by the old east wall | Bins, a loading bay, a chained gate, one dead floodlight, a camera pointing at the ground |
| Building site | Between the old wall and the new fence | Mud, a parked digger, steel panels with one coil of wire on top |
| The forest | Beyond the fence | Black and silent. Adrian has always hated forests at night |
| Petrol station | Closed for years, on the forest road | Four square scars where the pumps were, boarded windows, one buzzing streetlight, a small blue car |

![image1](images/image1.png)

Blackridge escape map · not to scale

The annex sits in the opposite direction from the kitchen, so every minute there is a minute spent moving away from safety.

### Companies and groups

| Name | Role |
|---|---|
| Corran Secure Transport | Moves prisoners and bills per prisoner, per journey. Adrian worked there for 11 years |
| HMP Blackridge | Contract prison that sends the Ministry a monthly occupancy return |
| The Ministry | Pays the bills. Its warrant numbers appear on the forms |
| Ashford Secure Hospital, Ferris Hill | Places named on the transfer forms |

### Characters

| Character | Who they are | Role in the game |
|---|---|---|
| Adrian Vale | Former Corran employee, convicted of strangling his wife. He says he did not do it | The player. Tired, careful, good at not noticing things |
| Elena Vale | Journalist who wrote in the margins of her books | Dead before the game's main story. Present through her book, her notes and her question |
| Mara Ellis | Around 60, grey hair pinned up, grey cardigan. 19 years in records, night shift | The hidden helper. The player only sees her back until the end |
| Director Harlan | Broad man with silver hair. Signed the transfer, and holds the laptop and door log | The threat behind glass. Seen, never fought |
| Dekker | Admin block officer, tie loose, coat on | The main face of the system. "I just carry people around." |
| Ostrowski | Old orderly who pushes the property trolley | Delivers the book in Level 1 |
| The night orderly officer | Carries the key pouch and looks at the floor | Walks Adrian down from the cell |
| The night baker | Works in the bakery with a radio on | Part of the kitchen sound. Never turns around |
| The two escort officers | Sent to take Adrian to the holding room | Pass the cleaning cupboard. Their words reveal the danger |
| Holder of Fob 0117 | Unknown. The name starts with D or B | The story's biggest open mystery |

### Rules of the prison

These come straight from the story, and the player learns them as game rules.

| Sound | Meaning |
|---|---|
| Three short knocks on a cell door | Routine check |
| A door left open for more than a few seconds | Someone made a mistake, or wants others to think so |
| Two knocks, a pause, then walking on | Shift change: "I'm leaving. Someone else is yours now." |
| Two knocks on the holding room door | Mara's signal that the door is open |
| One long siren note, then two short ones | The alarm for Adrian's escape |

### Handwriting guide

This is the story's quiet detective system, and the art team should make each style easy to recognise.

| Writing | Belongs to | Where it appears |
|---|---|---|
| Large, fast, never stays on the line | Elena | Book margins, *Did he know?* on the final form |
| Small, slanted, often pencil | Mara | Inside the book cover, *VALE, A.* on the envelope, *Not confirmed*, the notes on the case file |
| Clean and deliberate | Harlan | Signature on the memo and the transfer notice |
| Quick, practised, clean | Adrian | Every transfer form |
| Blue biro ticks | Seg unit staff | Roll sheets |
| Black marker | Unknown | "Nothing leaves here" |

### Look and feel

- **Colour (New idea):** grey and wet blue, with warm yellow only from lamps. Yellow means paper, and paper means danger.
- **Repeated images:** glass that turns into a mirror, hands, doors, a light that hums or flickers once.
- **Sound:** rain first, then building noises. Little or no music, as the story jokes about the moment "the music changed".
- **Pace:** slow and quiet until the siren, then fast.

## Game design

The whole game is one repeating choice: stay and read, or move and stay safe. All systems here are *New ideas* built on the story, and every number is a starting value to test.

### Core loop

1. **Listen** to the building and work out where people are.
2. **Move** through the dark parts of a space.
3. **Find** a document or a note.
4. **Read it or skip it.** The clock does not stop.
5. **Connect** what you read to what you already know.
6. **Move on** before the building catches up with you.

### Player actions

| Action | Keyboard and mouse | Gamepad | Notes |
|---|---|---|---|
| Move | WASD | Left stick | Slow by default. Adrian is tired |
| Look | Mouse | Right stick |   |
| Interact, read, sign | E or left click | A | Hold to sign |
| Crouch | C | B | Quieter and harder to see |
| Open Papers | Tab | Y | The game does not pause |
| Listen closely | Hold Q | Left trigger | Fades the rain and raises nearby sounds. Adrian cannot move |
| Run | Shift | Left stick click | Unlocks only after the siren |
| Pause | Esc | Start | Pauses the clock |

### Reading system

This is the most important system, so build it first.

- Documents open full screen, and each page turns by hand.
- The building stays audible behind the page, so footsteps can interrupt reading.
- Pencil notes and key lines are readable text. Long pages can use a typed version for accessibility.
- Signing is always possible from the first page: "Glance at the first page, sign the last."
- Adrian says nothing about what you skipped.

### The night clock

The clock is hidden, and the player feels it through sound. It starts when the holding room door opens.

| Event | Effect |
|---|---|
| Holding room door opens | 9 minutes on the clock |
| Adrian tells Dekker about the 8:47 call | 2 minutes less, so 7 minutes |
| 3 minutes left | The shift-change knocks start, far away |
| 1 minute left | Voices start moving towards the annex |
| Clock reaches zero before the yard | Adrian is caught. Restart from the last checkpoint |
| Adrian reaches the yard in time | The clock ends and the siren plays after the door log scene |

The story's choice to speak to Dekker now has a price. It shows the player that what you know is dangerous.

### Stealth

- There is one simple rule: stay out of sight and do not make noise close to people.
- Dark stripes in the service corridor hide you. Lit stripes do not.
- Officers see in a cone, and only a few patrol at a time.
- Wet concrete, the trolley and the steel panels are loud.
- If seen, you get about 2 seconds to break line of sight before you are caught.
- There is no health bar and no fight.

### Hidden reading score

The player never sees this score during play. Each item is worth 1 point, for a total of 10.

| # | Level | Action that scores |
|---|---|---|
| 1 | 1 The Last Night | Looks at the form on Elena's laptop before leaving |
| 2 | 1 The Last Night | Reads one of Elena's margin notes |
| 3 | 2 The Paperwork | Reads all 3 pages before signing |
| 4 | 2 The Paperwork | Opens all 12 case file pages |
| 5 | 2 The Paperwork | Marks 7:52 against 8:47 |
| 6 | 3 Left or Right | Reads the Corran transfer forms |
| 7 | 3 Left or Right | Compares the invoices with the occupancy return |
| 8 | 3 Left or Right | Follows the ledger to the empty June column |
| 9 | 3 Left or Right | Reads the red folder memo |
| 10 | 4 The Wall | Tries the door log at all 4 angles |

**Low** is 0 to 4 points, and **High** is 5 to 10. Going left skips the annex, so that route uses its own ending instead.

### Endings

The last scene follows the story. The player's first answer is always "I didn't read them." Mara replies, "That isn't what she asked." Then the player gives the real answer.

| Ending | Needs | Final answer | What happens |
|---|---|---|---|
| Not Confirmed | Annex, High | "No. I didn't know." | The story's ending. Dawn comes, and the question stays on the page |
| The Clean Signature | Annex, Low | "No. I didn't know." | The same words, but the final record lists every page left unopened |
| Should Have Known | Annex, High | "I should have." | New line. Adrian takes the blame he avoided in the story |
| Straight Here | Went left | Any | Mara gets what she planned, but Adrian has no ledger or door log, and cannot answer Elena properly |
| The Empty Column | Any route | Says nothing | Mara waits. The page holds its empty answer box as the sky gets lighter |

Every ending closes on **The Record**, a filled-in form that shows times, pages opened and pages skipped. It uses the same flat tone as the Prologue's last line.

### Being caught

Being caught is not an ending. The screen cuts to a seg roll sheet with Adrian's name at the top, and a line of blue ticks that stops. The player restarts at the last checkpoint.

## Level design

The game has 5 levels, about 38 minutes in total, with one real split in Level 3. Each level below is one Unity scene, written as a build spec for designers and programmers.

![image2](images/image2.png)

Level flow · 5 levels, 1 split, 5 endings

Going right costs most of the night clock, but it is the only way to see the proof.

### Build rules for all levels

Build these shared parts once, then every level only needs layout, content and triggers. All sizes, speeds and times are starting values to tune in playtests.

| Level | Scene name | Story part | Target time | Checkpoints |
|---|---|---|---|---|
| 1 The Last Night | L1_LastNight | Prologue, Chapter 1 | 7 min | Level start, cell start |
| 2 The Paperwork | L2_Paperwork | Chapter 2 | 10 min | Level start, holding room |
| 3 Left or Right | L3_LeftOrRight | Chapter 3 | 8 min | Level start |
| 4 The Wall | L4_TheWall | End of Chapter 3, Chapter 4 | 7 min | Level start, siren, top of wall |
| 5 Before Light | L5_BeforeLight | End of Chapter 4, Epilogue | 6 min | Level start, Mara's car |

**Shared systems**

| System | What it must do |
|---|---|
| Player controller | First-person movement, crouch, Listen, limp mode, input lock during scripted moments |
| Interaction | Short ray from the camera. Shows one word such as *Read*. Supports press and hold |
| Document viewer | Opens pages from a data asset. The game keeps running behind it. Reports which pages were opened |
| Mark tool | Lets the player place a pencil mark on set lines. Reports which lines are marked |
| Dialogue | Plays voice and subtitles, shows up to 3 choices, reads and sets flags |
| Game state | Stores all flags in one object, and saves them at each checkpoint |
| Night clock | Hidden countdown that fires events at set times |
| Officer AI | Walks set waypoints, sees in a cone, hears noise events, calls Caught |
| Noise | Each surface sends a noise event with a radius when the player steps on it |
| Light zones | Trigger boxes that mark the player as hidden or visible |

**Player speeds and detection**

| Value | Number |
|---|---|
| Walk | 1.6 m/s |
| Crouch | 1.0 m/s |
| Run | 3.5 m/s, after the siren only |
| Limp | 1.2 m/s, no run |
| Officer sight | 10 m, 60 degree cone. Blocked by walls. Reduced to 3 m if the player is in a dark zone |
| Time to be caught | 2 seconds in sight |
| Noise radius | Crouch 1 m, walk 3 m, run 8 m. Double on loud surfaces |

**Flags**

| Flag | Type | Set in | Scores a point |
|---|---|---|---|
| read_laptop | Yes/No | Level 1 | Yes |
| margin_count | Number, 0 to 5 | Level 1 | Yes, if 1 or more |
| read_all_transfer_pages | Yes/No | Level 2 | Yes |
| opened_all_case_pages | Yes/No | Level 2, can finish later | Yes |
| marked_847 | Yes/No | Level 2, can finish later | Yes |
| told_dekker | Yes/No | Level 2 | No |
| route | Left or Right | Level 3 | No |
| read_corran_forms | Yes/No | Level 3 | Yes |
| compared_bills | Yes/No | Level 3 | Yes |
| followed_ledger | Yes/No | Level 3 | Yes |
| read_red_folder | Yes/No | Level 3 | Yes |
| has_door_log | Yes/No | Level 3 | No |
| has_mat | Yes/No | Level 4 | No |
| tried_4_angles | Yes/No | Level 4 | Yes |

**Ending logic**

```
score = number of scoring flags that are true

if answer == silent: ending = The Empty Column
else if route == Left: ending = Straight Here
else if answer == should_have: ending = Should Have Known
else if score >= 5: ending = Not Confirmed
else: ending = The Clean Signature
```

The *I should have* answer appears only when the route is Right and the score is 5 or more.

### Level 1: The Last Night

The player walks out on Elena, then wakes up 14 months later in a cell with her book. This level teaches reading, Listen and handwriting, with no way to fail.

**Spaces**

| Area | Size | Must contain |
|---|---|---|
| Flat kitchen | 4 x 5 m | Table, chair with coat, laptop, fridge, radiator, window, flickering ceiling light |
| Flat hall | 1.5 x 3 m | Front door |
| Cell | 2.2 x 4 m | Bed, mattress, steel door with flap, humming light |

Build both spaces in one scene, far apart. A fade moves the player from one to the other.

**Play flow**

| # | Trigger | What happens | Next |
|---|---|---|---|
| 1 | Level starts | Player stands in the kitchen, facing Elena at the table. Rain and fridge sounds play | Dialogue starts |
| 2 | Dialogue | 3 exchanges, up to 3 reply choices each. Choices change tone only | Move unlocks |
| 3 | Player presses E on the laptop (optional) | Form opens. If open for 3 seconds, set *read_laptop* | Back to the room |
| 4 | Headlights cross the window | Car sound and light sweep. Elena looks at the window | Elena's last lines |
| 5 | Player presses E on the coat | Adrian says "Not tonight, Elena." | Door opens to interaction |
| 6 | Player reaches the hall door | Camera turns back. Elena turns to the laptop. Light goes off for 0.2 seconds, and a shape shows in the window | Input locks |
| 7 | Door closes | Black screen. Text: *It was 7:55 p.m. According to the official record, nothing important happened after that.* | Fade to the cell |
| 8 | Cell starts | Text: *Fourteen months later.* A scrape and the flap opens. Ostrowski speaks. The book slides under the bed | Move unlocks |
| 9 | Player crouches and takes the book | Book opens at the inside cover: "If they tell you the time, check who wrote it." | *Times* page gets its first line |
| 10 | Player turns pages (optional) | 5 margin notes can be found. Each adds 1 to *margin_count* | Book can be closed |
| 11 | Three knocks next door | Prompt: hold Q to Listen. This teaches the sound rules | Player can lie down |
| 12 | Player lies on the bed, or 3 minutes pass | A key turns. Dekker: "Up. Shoes." | Load Level 2 |

**Elena's margin notes**

1. *Who signs for the ones nobody visits?*
2. *Not one villain in this chapter. Just staff.*
3. *Received by whom?*
4. *A. says I read like a lawyer. He doesn't read at all.*
5. *Ask M. again. She knows which shelf.*

**Lights and sound:** warm kitchen light with rain on the window, then flat grey in the cell. The light hum in the cell should grow slowly louder while the player reads.

**Assets needed:** Elena model with 3 animations (stand, look at window, turn to laptop), Ostrowski voice only, book model, flat props, cell props.

**Done when:** a player can finish without help, the book stays in the cell, and skipping every optional item still leads to Level 2.

### Level 2: The Paperwork

The player signs the transfer, steals the envelope and finds the lie in the case file. It ends when two knocks open the holding room door.

**Spaces**

| Area | Size | Must contain |
|---|---|---|
| Stairs and gate | 12 m path | Landing, stairs, barred gate to the admin block |
| Admin corridor | 24 x 2.5 m | Carpet, dark offices, Director's frosted glass door with a lit shape behind it |
| Records desk | Middle of the corridor | Desk, lamp, mug on envelope, night log, board of key hooks, records door |
| Holding room | 2.5 x 3.5 m | Bench, steel door, narrow glass panel, one bar of light on the floor |

**Play flow**

| # | Trigger | What happens | Next |
|---|---|---|---|
| 1 | Level starts | Follow Dekker and the night officer. They wait if the player stops | Reach the gate |
| 2 | Reach the gate | The night officer turns back. Dekker goes on alone | Corridor |
| 3 | Pass the Director's door | A still shape stands behind the frosted glass | Continue |
| 4 | 8 m from the desk | A woman in a grey cardigan gathers files and walks into records. Only her back shows | Door swings to |
| 5 | Reach the desk | Seat the player. The 3-page form opens. Dekker: "It's one page, Vale." | Player reads or signs |
| 6 | All 3 pages opened before signing | Set *read_all_transfer_pages*. Page 2 shows tomorrow's date crossed out and tonight's written in | Sign |
| 7 | Player closes the form | Dekker writes in the night log. The mug and envelope corner can be used | Take envelope |
| 8 | Player takes the envelope | Case file enters Papers | Hold E to sign |
| 9 | Signed | Dekker shuts the log and moves the player to the holding room | Checkpoint |
| 10 | Door locks | Player sees the key go back on its hook through the glass | Read the case file |
| 11 | Player stands in the bar of light and opens Papers | Case file can be read only inside the light | Find the lie |
| 12 | Player marks both 7:52 and 8:47 | Set *marked_847*. The *Times* page updates | Continue |
| 13 | All 12 pages opened | Set *opened_all_case_pages* | Dekker appears |
| 14 | Dekker appears, after step 13 or 5 minutes | Player chooses: "There's a call on my wife's phone at 8:47." or say nothing | Choice |
| 15a | Player speaks | Set *told_dekker*. Dekker's questions play, then he goes to phone the Director | Step 16 |
| 15b | Player stays silent | Dekker: "Escort's on its way. Sit down, Vale." He walks off | Step 16 |
| 16 | 20 seconds later | Two knocks. Pause. Light steps walk away. Door opens to a push | Load Level 3 |

The player can sign before taking the envelope. Dekker keeps writing in the log until it is taken, so nobody can miss it.

**Case file pages**

| Page | Content | Key item |
|---|---|---|
| 1 | Summary | "Victim's last phone activity: 7:52 p.m." and pencil note *Not confirmed* |
| 2 to 3 | Evidence list | Door system fault, laptop not recovered |
| 4 to 5 | Full phone log | 8:47 p.m. outgoing call, 40 seconds, internal Blackridge line |
| 6 to 11 | Police notes and filler pages | Writer to supply. Some names blacked out |
| 12 | Neighbour statement, corner torn off | Back of page: "Two knocks, then the door." and "Old petrol station, forest road. Before light." |

**Hidden detail:** when Dekker writes in the log, his fob hangs from his belt. If the player looks closely, it shows the last two digits, *17*. Nothing in the game points this out.

**Lights and sound:** warm corridor, then near dark in the holding room. Footsteps overhead, far doors and water in the pipes keep the room alive while the player reads.

**Assets needed:** Dekker model with walk, sit and write animations. Night officer. Mara back-view walk. All form and case file page art.

**Done when:** the player cannot leave without the envelope, unread pages stay in Papers for later, and both Dekker choices reach step 16.

### Level 3: Left or Right

The night clock starts here. The player chooses safety or the truth, and this is the only level with a clock that can fail them.

**Spaces**

| Area | Size | Must contain |
|---|---|---|
| Admin corridor, end section | 12 x 2.5 m | Empty hook on the board, Dekker's voice from the right, fire door at the left end |
| Junction | 3 steps down | No signs. Kitchen smell cue to the left, faint lamp to the right |
| Service corridor, annex side | 16 x 2.5 m | Pipes, 3 m stripes of light and dark, cleaning cupboard halfway |
| Service corridor, kitchen side | 14 x 2.5 m | Same stripes, door to the kitchen at the end |
| Records annex | 8 x 20 m | Wide door with a wire panel, trolley across the door, 5 rows of shelves, desk and lamp at the far end |

**Play flow**

| # | Trigger | What happens | Next |
|---|---|---|---|
| 1 | Level starts | Start clock at 9 minutes, or 7 if *told_dekker*. Save checkpoint | Player moves |
| 2 | Player goes right in the corridor | Dekker's voice gets louder. If he sees the player, Caught | Player should go left |
| 3 | Player goes through the fire door | Reach the junction. Maintenance man starts his route | Choice |
| 4a | Player walks 4 m to the left | Set route to Left | Step 10b |
| 4b | Player walks 4 m to the right | Set route to Right | Step 5 |
| 5 | Reach the annex door | Crouch past the trolley. Hitting it makes a loud noise event | Enter the annex |
| 6 | Player finds the Corran box | Forms open. Set *read_corran_forms* after 3 forms. Peter Lowe's form is always on top | Shelf search |
| 7 | Player opens the invoices and occupancy return | Set *compared_bills*. Text in Papers: *One man. Two bills.* | Ledgers |
| 8 | Player opens ledgers for March, April, May and June | June column is empty. Set *followed_ledger*. Prompt: *Sit down*. If used, Elena's voice plays "It's a form." | Desk |
| 9 | Player opens the red folder at the desk | Set *read_red_folder*. Press E on the door log to set *has_door_log*. | Exit past "Nothing leaves here" |
| 10a | Right route, player leaves the annex | Voices start behind the player. The cupboard door shows *Hide* | 8 seconds to hide |
| 10b | Left route, player nears the kitchen door | Officers' lines play far behind. No cupboard scene | Step 12 |
| 11 | Player is inside the cupboard | Two officers pass and say the story's lines. Input locks for 15 seconds | Step 12 |
| 12 | Player opens the kitchen door | Load Level 4. Clock keeps running | Level 4 |

**Scoring rules for the annex**

- Each scored action counts only when the page has been open for 3 seconds.
- Documents can be read in any order, but *compared_bills* needs the forms to be read first, so the name means something.
- The player can leave at any time. There is no check that says they read enough.

**The puzzle document: Peter Lowe**

| Document | What it shows |
|---|---|
| Transfer form | Moved from Blackridge to Ashford in March, two years ago. Signed by Adrian |
| Corran invoice | Journey paid in full |
| Occupancy return | Still held and paid for at Blackridge in June |
| Seg ledger, March to May | Ticked each night in blue biro |
| Seg ledger, June | Name at the top, empty column |
| Seg ledger, July | Name gone |

**Clock events**

| Clock time left | Event |
|---|---|
| 3:00 | Two knocks and a pause far above, repeating down the landing |
| 1:00 | Voices start moving towards the annex |
| 0:30 | Lights come on at the fire door end |
| 0:00 | Officers reach the player. Caught |

**Stealth setup**

- One maintenance man walks the corridor from the fire door to the kitchen side and back, about every 60 seconds.
- He stops at each end for 5 seconds, and has the normal sight cone.
- Dark stripes use the dark zone rule. The annex has no guards.

**Lights and sound:** corridor stripes must be clear even at low brightness. In the annex, the only strong light is the desk lamp. The lamp buzz gets louder as the clock drops.

**Assets needed:** Maintenance man with walk cycle. Two officer models for the cupboard scene, seen through the door gap. Shelves, boxes, ledgers and all document art.

**Done when:** the left route takes under 2 minutes, a full annex read fits inside 7 minutes for a new player, and the clock fails nobody on the left route.

### Level 4: The Wall

The slow game turns fast. The player crosses the kitchen, has one quiet moment at the bins, then runs from the siren and climbs out of Blackridge.

**Spaces**

| Area | Size | Must contain |
|---|---|---|
| Kitchen and bakery | 12 x 8 m | Sinks, rubber mats, serving hatch with glass, bakery door, radio, back door held by a crate |
| Service yard | 20 x 15 m | Bins, loading bay, drainage channel, chained gate at the kitchen end |
| Old east wall | 3.5 m high | Drainpipe at the dark corner, camera bracket pointing down, dead floodlight |
| Building site | 12 m deep | Mud, parked digger |
| Temporary fence | 3 m high | Steel panels, one coil of wire on top |

**Play flow**

| # | Trigger | What happens | Next |
|---|---|---|---|
| 1 | Level starts | Night clock continues. Baker's radio plays, and he works with his back to the player | Cross the kitchen |
| 2 | Player reaches the sinks | Mat shows *Take*. Set *has_mat* | Back door opens to interaction |
| 3 | Player tries the back door without the mat | Adrian looks back at the sinks. Door stays shut | Step 2 |
| 4 | Player steps outside | Rain gets loud. Stop the night clock | Yard |
| 5 | Player reaches the bins | Auto crouch and input lock. If *has_door_log*, the log opens | Step 6 |
| 6 | Player tilts the page with the mouse | 4 angle points. All 4 sets *tried_4_angles*. Half a letter shows: D or B | Rain cue |
| 7 | After step 6, or at once if no door log | 12-second memory: the flat, the flicker, the figure under the streetlight looking up | Step 8 |
| 8 | Memory ends | Siren plays: one long note, two short. Lights turn on bank by bank. Run unlocks. Checkpoint | Run |
| 9 | Player runs | 40-second search timer starts. Officers come from the kitchen end | Reach the corner |
| 10 | Player touches the gate (optional) | Chain rattles. Adrian says nothing. Time is lost | Reach the corner |
| 11 | Player reaches the drainpipe | Press E to climb. Hold forward to go up | Climb |
| 12 | Halfway and near the top | Two scripted slips, with knee impact and camera shake. Limp is on from now | Top of wall |
| 13 | Top of the wall | Search timer stops. Short look at the site and forest. Checkpoint | Drop down |
| 14 | Player drops into the mud | Move at limp speed. Mud is a loud surface | Cross to the fence |
| 15 | Player reaches the fence | Panels rattle when climbed. Hold forward | Top of the fence |
| 16 | Top of the fence | Press E to lay the mat over the wire | Lie flat |
| 17 | Lying flat | Two torch beams sweep for 12 seconds. Any movement input = Caught | Beams leave |
| 18 | Radio crackles | Beams swing away | Step 19 |
| 19 | Hanging on the far side | Hold E to hang. Release to let go | Load Level 5 |

**Fail states**

| Failure | Restart at |
|---|---|
| Night clock reaches zero in the kitchen | Level start, with clock at 2 minutes |
| Search timer reaches zero | Siren checkpoint |
| Player moves during the torch scene | Top of wall checkpoint |

**Climb control:** do not build free climbing. The pipe and fence are fixed paths, and the player only holds forward. Gamepad uses the left stick.

**Lights and sound:** the dark corner must stay the darkest place on screen, so the player finds it without a marker. The baker's radio fades into rain, and rain fades under the siren.

**Assets needed:** baker with one work loop. Mat prop. Memory scene built from Level 1's flat. Digger, fence panels, wall, floodlights, torch beam effect.

**Done when:** all 3 failures restart correctly, the player can always find the corner without text, and a new player reaches the wall inside 40 seconds on the second try at most.

### Level 5: Before Light

The player limps through the forest to Mara's car and gives the final answer. Nothing can go wrong here, because the danger is now the question.

**Spaces**

| Area | Size | Must contain |
|---|---|---|
| Forest path | 120 m long, about 3 m wide | Thick trees on both sides, soft invisible walls, grey light at the far end |
| Forest road | 20 m | Wet tarmac leading to the forecourt |
| Petrol station | 25 x 20 m | Four square pump scars, boarded shop with old posters, one streetlight, small blue car |

**Play flow**

| # | Trigger | What happens | Next |
|---|---|---|---|
| 1 | Level starts | Player lies in wet leaves. Black screen, shouting beyond the wall | Stand up |
| 2 | Player stands | Limp mode. Run is off. No fail state | Walk the path |
| 3 | Halfway along the path | Siren stops. Rain fades. Only steps remain | Walk on |
| 4 | Reach the forecourt | Sky is grey. Streetlight buzzes. Car window comes down when the player is 4 m away | Checkpoint |
| 5 | Dialogue with Mara | Camera holds at the car window. Grey cardigan shows on the back seat | Dialogue flow |
| 6 | Mara hands over the form | Document opens: Adrian's signature and Elena's writing, *Did he know?* | Answer |
| 7 | First answer | Only choice: "I didn't read them." Mara: "That isn't what she asked." | Final answer |
| 8 | Final answer | Choices: "No. I didn't know.", "I should have." if allowed, or wait 20 seconds to say nothing | Pick the ending |
| 9 | Ending plays | Short scene, then The Record screen, then main menu | End |

**Mara's lines change with the player's actions**

| Condition | First line or change |
|---|---|
| Right route | "You were meant to come straight here." Adrian: "I went to the annex." |
| Left route | "You came straight here. Good." Skip the annex lines |
| *has_door_log* is true | Adrian shows the log. Mara looks at it and says nothing about the name |
| Case file page 4 was opened | Adrian can ask about the 8:47 call. Her "I let it ring" speech plays |
| Page 4 not opened | Mara tells the call story herself, in shorter form |
| *told_dekker* is true | Mara adds: "They moved faster because of you." |

The lines above with a story source come from the Epilogue. The left-route line and the Dekker line are new.

**Ending scenes**

| Ending | Last image |
|---|---|
| Not Confirmed | Adrian looks at Elena's writing as the dark thins |
| The Clean Signature | Same image, then The Record lists each unopened page |
| Should Have Known | Mara nods once and starts the engine |
| Straight Here | Adrian looks at the form with nothing to compare it to |
| The Empty Column | Sky gets lighter, and the answer box stays empty |

**Lights and sound:** the light change from black to grey is the level's main effect. Drive it by the player's position on the path, so it can never stall. There is no music until The Record.

**Assets needed:** tree set, ground leaves, forecourt, car exterior, Mara face and upper body model with talk animation, final form art.

**Done when:** all 5 endings can be reached, The Record shows correct values for each, and every dialogue condition above has been tested.

## Menu design

Every menu is a piece of prison paperwork, so the player signs forms from the first second. All of this section is a *New idea*.

![image3](images/image3.png)

Menu flow · 7 screens

### Style rules

- **Look:** grey scanned paper, slightly crooked, with stamps and typed boxes.
- **Buttons:** tick boxes and signature lines, never shiny game buttons.
- **Sound:** pen scratch for confirm, a stamp for big choices, a page turn for back.
- **Text:** typed text for menu options, with handwriting only for story notes.
- **Motion:** paper slides in from the side. Nothing bounces.

### Main menu

The main menu is a Corran transfer form on a desk under one lamp, with rain on the window behind it.

| Option | Form label | What it does |
|---|---|---|
| Continue | Resume transfer | Loads the last checkpoint. Hidden if there is no save |
| New game | New transfer | Asks the player to sign, then starts Level 0 |
| Chapters | Roll sheet | Opens level select, after the game is finished once |
| Settings | Conditions of transfer | Opens settings |
| Credits | Staff list | Shows the team names |
| Quit | Sign out | Closes the game after one check |

![image4](images/image4.png)

Main menu mock-up · a Corran transfer form

After one ending, a small line in slanted pencil appears on the menu form: *Check who wrote it.*

### Pause menu

The pause menu is a clipboard held over the frozen scene. It offers Resume, Settings, Last checkpoint and Quit to menu. The clock stops, and the rain keeps playing quietly.

### Settings

| Tab | Options |
|---|---|
| Sound | Master, rain and ambience, voices, effects |
| Picture | Resolution, full screen, brightness, quality |
| Controls | Mouse speed, invert look, change keys, hold or toggle for crouch and Listen |
| Reading | Text size, typed version of handwriting, easy-read font |
| Accessibility | Subtitles, captions for important sounds, sound direction icons, less flicker, no night clock |

Captions for sounds are required because sound carries game rules. For example, a caption should say *Two knocks. A pause.*

### Papers screen

This is the only inventory. Adrian carries his papers under his shirt, and the player opens them with Tab while the game keeps running.

| Part | Contents |
|---|---|
| Papers | Case file, door log and anything else Adrian keeps |
| Marks | Pencil marks the player places on lines they think matter |
| Times | A hand-drawn list of times Adrian has checked, which fills in as he reads |

There is no objective list and no map. The Times page gives the player enough help to avoid getting lost in the plot.

### In-game display (HUD)

The screen stays almost empty.

- **Small dot:** shows the centre of the screen, and can be turned off.
- **Action word:** a small word such as *Read*, *Sign* or *Open* near objects.
- **Hold ring:** a thin ring around the dot for hold actions.
- **Sneak signal:** the sound of Adrian's own breath gets louder when he is close to being seen.
- **No clock, no health bar, no map, no score.**

### Chapter select

This screen is a seg roll sheet. Each level is a name on the sheet, with a blue tick for each finished level. Empty columns show unfinished levels and endings not yet found.

### Loading and saving

- **Loading screen:** a slow-filling line of ticks, with one short line such as *Date of transfer: tonight.*
- **Saving:** automatic at each checkpoint in Level design. The only sign is a small stamp reading *Logged*.
- **Save slots:** one slot. It matches the idea of a single record.

### Caught screen

This is the roll sheet with Adrian's name and ticks that stop. It offers Last checkpoint and Quit to menu.

### The Record: end screen

This is a form with typed fields, and the game fills them in one at a time.

| Field | Example |
|---|---|
| Subject | VALE, A. |
| Time of departure | The time the player left the holding room |
| Pages opened | 21 of 34 |
| Route | Left or Right |
| Spoke to Dekker | Yes or No |
| Answer given | The player's final answer |
| Remarks | Blank, with *Not confirmed* in pencil beside it |

The example page numbers are placeholders until the document list is final.

## Production notes

The biggest risk is building too much world, so keep the map small and let the paper do the work.

**Suggested 4-month plan**

1. **Month 1:** build the reading system, night clock and one test room in plain grey blocks. Write every document.
2. **Month 2:** block out all 5 levels and make the game playable from start to end. Add stealth and the hidden score.
3. **Month 3:** add art, sound, voices and menus. Run the first outside playtest.
4. **Month 4:** fix bugs, tune the clock, polish the endings and stop adding features.

**If time runs short, cut in this order**

1. Gamepad support
2. The Empty Column ending
3. Chapter select
4. The forest walk in Level 5, replaced by a short cut to black
5. Patrolling officers, keeping only the scripted cupboard scene

## Story decisions

These answers are now locked for the build. Writers can change them, but Levels 1, 2 and 3 use them directly.

| Question | Decision | Why |
|---|---|---|
| Who owns Fob 0117? | Dekker. This stays a team secret, and the game never says it | He fits the D, and his reaction to the 8:47 call shows he knows something |
| How does the player get a hint? | His fob shows *17* in Level 2, if the player looks closely | It rewards careful readers without solving the mystery |
| Who made the 8:47 call? | Elena | She was alive after Fob 0117 entered at 8:32, and Mara's guilt only matters if Elena really called |
| Segregation or maximum security? | Segregation unit | The story's disappearing names depend on it |
| What do Elena's margins say? | The 5 notes in Level 1 | They point to forms, staff and Mara without giving the answer |
| What is the prisoner's name in the annex? | Peter Lowe | It is plain, and its first letter does not mix with the D or B clue |
| Harlan through glass? | The kitchen serving hatch has a glass screen | This keeps Chapter One true with one small art detail |
| What is the final title? | *Not Confirmed* | It comes from Mara's pencil note, suits the paperwork theme and gives nothing away |
