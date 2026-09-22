# Initial Tappy controller artwork inventory

The source images under `F:\TAPPY\PAD IMAGES` predate this project-start package.
The separate controller-image processing handoff is complete and reconciled below:
all source byte streams were preserved, two PNG originals were relocated under
`originals`, and eight transparent derivatives were produced. Those controller
images began as raw/reference candidates. Selected runtime integrations and later
owner approvals are recorded chronologically below, including the September 21
public-publication scope. The raw collection is not blanket-approved. The separate
owner-approved Tappy brand set is recorded below and is embedded in the app.

| Initial source filename | Likely device/category | Initial status |
|---|---|---|
| `3Dconnexion SpacePilot PRO USB 3DX-600037.png` | 3D navigation/controller device with buttons | Advanced-provider candidate; protocol and image rights need review |
| `free wolf freewolf k15 39.webp` | Freewolf K15-style one-handed gaming keypad | Reference candidate; compare with the JPG and confirm exact model |
| `freewolf free wolf ziyo lang k15 39.jpg` | Freewolf/K15-style one-handed gaming keypad | Reference candidate; exact branding/model needs confirmation |
| `Microsoft X821504_001 product id 02010_486_0126212_00934.jpg` | Microsoft-branded hand controller/keypad candidate | Exact product identity and usable view need confirmation |
| `Microsoft X821504_001 product id 02010_486_0126212_00934(wood).jpg` | Alternate view/background of the same Microsoft candidate | Compare only; do not register both as distinct hardware |
| `RAZER_tartarus RZ07-0103_0100.png` | Razer Tartarus one-handed gaming keypad | Strong layout candidate; exact revision/protocol requires real-device evidence |
| `Targus PAUK10U.webp` | Targus PAUK10U USB numeric keypad | Strong standard-numpad candidate |
| `TargusmodelPAUK10U ITEM NO 10.jpg` | Alternate Targus PAUK10U source | Compare views and retain the better factual source |

## 2026-09-18 Targus local test integration

The owner confirmed the silver PAUK10U (Backspace at upper right, 000 beside 0)
for the requested local test build. `PAD IMAGES/Targus PAUK10U.png` was copied
without modification to `src/Tappy.App/Assets/Controllers/targus-pauk10u.png`.
SHA-256: `AB94186FE344DEDCECF6F546FCB804E9E2F38FBDF2618758227FEFEF70604148`.
The app crops only the transparent horizontal margin at rendering time, to
`x=375, y=0, width=625, height=880`. Original bytes remain unchanged. Dark and
light previews were inspected. No button recoloring or RGB support is implied.
Owner model confirmation is not a third-party image license: source URL and
public redistribution permission remain to be established before public release.
See [multi-device test notes](MULTI_DEVICE_TABS.md) for the unverified 000 signal.

### Targus straight-on replacement, 2026-09-18

At the owner's explicit request, the local test asset now uses
`PAD IMAGES/TargusmodelPAUK10U ITEM NO 10.png`, copied byte-for-byte to
`src/Tappy.App/Assets/Controllers/targus-pauk10u-front.png`.
SHA-256: `FD324FAEF9D3E033DC93FD462B55E80709264CEFF8CBD54CD60EDCA0B238B874`.
This replaces the skewed photo in the application resource list; the older source
is preserved. Runtime crop: `x=350, y=0, width=670, height=880`. All 19 highlight
rectangles were realigned inside the key faces, reviewed together in a rendered
preview, and checked pairwise for overlap. Enter receives one tall rectangle.
No source pixels, legends, or key colors were edited. Public image licensing
remains subject to the release review above.

## 2026-09-18 Microsoft Bluetooth Number Pad local test integration

At the owner's explicit request, the X821504-001 keypad uses
`PAD IMAGES/Microsoft X821504_001 product id 02010_486_0126212_00934.png`, copied
byte-for-byte to `src/Tappy.App/Assets/Controllers/microsoft-bluetooth-number-pad.png`.
SHA-256: `5CB5EC0A940C33C7570DB68F3D405DDF49012BE41C32620AD03D4697213FE767`.
Render-only crop: `x=330, y=0, width=720, height=880`. Black key faces and legends
remain unchanged. All 17 non-overlapping key highlights were reviewed together
in the rendered app, with tall +/Enter and wide 0. The layout is selected by the
observed Bluetooth model signature, not by a product-name guess. This is an
owner-requested local test asset; public redistribution rights remain unverified.

## Asset rules

- Preserve every original filename and source file. Never overwrite or delete a raw
  reference while producing a derived asset.
- Record source URL/owner, license or permission status, model confidence, view,
  processing history, and reviewer approval before shipping an image.
- Remove background, cord, and plug only when doing so does not alter the controller.
  Preserve logos, legends, key count, geometry, textures, colors, proportions, and
  shadows that belong to the hardware. Do not invent missing sides or keys.
- Correct rotation and perspective conservatively. Never stretch or crop controls.
- Preview transparent derivatives against both light and dark application surfaces.
- Treat similar shells and alternate photographs as views of one device unless
  hardware evidence proves distinct models.
- Registry matching requires protocol/identity evidence. A good photograph does not
  make a controller “verified.”
- Use generic code-rendered layouts whenever image identity, rights, or quality is
  uncertain.
- Final application assets belong in a canonical tracked controller-library source,
  not mixed into `PAD IMAGES`. Build validation must catch missing references,
  unlicensed sources, or accidental raw-file packaging.

## 2026-09-02 processing handoff reconciliation

The separate image-processing pass is complete. This section records what changed;
it does **not** approve an image for runtime use. All eight source byte streams are
still present. The two original PNGs were moved under `PAD IMAGES/originals`, while
same-name processed derivatives now occupy their former top-level paths. The other
six source files remain at their original top-level paths. No first-milestone
controller registry or package references this directory.

Every processed controller derivative is a `1370 x 880` transparent ARGB PNG:

| Processed derivative | SHA-256 |
|---|---|
| `3Dconnexion SpacePilot PRO USB 3DX-600037.png` | `75C9AC881254F592F05A7C1E2E681FB044115016EA1C8CFF47518B5A10566701` |
| `free wolf freewolf k15 39.png` | `D0A16589F9F0A9787703EEA50AC23166A5A3FE708595810708CD0D93201FCC39` |
| `freewolf free wolf ziyo lang k15 39.png` | `F515FFA1FE482782E3B789B122D15DFB5EA3DD727E39725FE93026B7167328A6` |
| `Microsoft X821504_001 product id 02010_486_0126212_00934.png` | `5CB5EC0A940C33C7570DB68F3D405DDF49012BE41C32620AD03D4697213FE767` |
| `Microsoft X821504_001 product id 02010_486_0126212_00934(wood).png` | `8D0967B9BA09650EB93F7DC063A4695695C27C1695F87E631B58E72B536A0519` |
| `RAZER_tartarus RZ07-0103_0100.png` | `E6E99B9A512D0CBDA5F724EC49F434B343DCAF5EE1B5BB56EE4CB0090DA1DBF5` |
| `Targus PAUK10U.png` | `AB94186FE344DEDCECF6F546FCB804E9E2F38FBDF2618758227FEFEF70604148` |
| `TargusmodelPAUK10U ITEM NO 10.png` | `FD324FAEF9D3E033DC93FD462B55E80709264CEFF8CBD54CD60EDCA0B238B874` |

Protected PNG sources now under `PAD IMAGES/originals` retain these hashes:

- `3Dconnexion SpacePilot PRO USB 3DX-600037.png` —
  `C55F9DF861833DB977868DCD8DCA62A4254B04E4109F4312DD0A806B53271E03`
- `RAZER_tartarus RZ07-0103_0100.png` —
  `5A87D5D3AB598AF92C283E848C21BB90BF9BFCDB31876C2D1FCB0328E9A553DC`

`PAD IMAGES/originals/tappy_pads_preview_light_dark.jpg` is a `1380 x 3840`
review sheet with SHA-256
`092862959E12838BEA3F7EFEFED540E64B1AB47C42C6B520DDF044C9F48E52B2`.
Despite its current folder, it is derived review material rather than an original.

Before any derivative can ship, record its source URL/owner, usage rights, exact
model confidence, protocol evidence, processing history, and human approval. Until
then, Tappy uses generic code-rendered layouts and `.gitignore` excludes the entire
`PAD IMAGES` tree from source control, builds, and portable artifacts.

## 2026-09-03 owner-supplied Logitech G13 locator

The product owner photographed the attached physical G13 and supplied the original
directly for the requested in-app visual locator. This is the first narrowly
approved runtime controller image; it does not approve any other derivative.

- Protected original: `PAD IMAGES/originals/Logitech G13 user photo 20260903_124613.jpg`
  (ignored, preserved locally), SHA-256
  `25A49B84273170E3E2D8CFDC21F97B3B34DC47977DE9BC54E6F29FCE7BF10F30`.
- Original runtime derivative retained: `src/Tappy.App/Assets/Controllers/logitech-g13-user-photo.png`.
- Tight neutral runtime derivative: `src/Tappy.App/Assets/Controllers/logitech-g13-tight-neutral.png`,
  `1174 x 1339` RGBA PNG.
- Ownership/permission: owner-created and owner-submitted; explicitly requested for
  the Tappy controller-photo UI in this project.
- Processing: the built-in image editor removed the tabletop, surrounding objects,
  and loose cable while preserving the photographed controller, labels, geometry,
  and perspective. A first opaque-checkerboard output and a later opaque crop were
  rejected. The accepted derivative was mechanically verified as 32-bit ARGB with
  transparent corner pixels; WPF crops only its transparent canvas at render time.
- Runtime scope: embedded as an application resource and selected only for the exact
  `raw-hid-g13`, VID `046D`, PID `C21C` identity. The separate assignment grid remains
  interactive; 39 non-interactive hotspots mirror grid selection and physical input.
- Evidence boundary: visual alignment and software state mapping do not promote G13
  hardware support. Physical HIL and Controller Passport gates remain unchanged.

## 2026-09-02 Freewolf enumeration note

With a user-identified Freewolf K15 candidate attached, the sanitized descriptor
probe now reports one authoritative ContainerId group at VID `1A2C`/PID `2D43`,
containing four Raw Input keyboard interfaces with reported total-key capabilities
of 56 and 264. No key events were captured. The grouping is implemented and covered
by deterministic tests, but the observation does not prove physical key behavior,
exact photo-to-unit identity, image rights, or Functional/Verified support and does
not approve either Freewolf derivative for shipping.

The SpacePilot Pro image remains only a visual/provider candidate. Dedicated G13
support does not supply a SpacePilot implementation: the two devices can share Raw
Input transport, identity, selection, lifecycle, and cleanup concepts, but not a
report protocol or decoder.

## 2026-09-03 owner-approved Tappy brand set

The product owner explicitly directed Tappy to use the following three supplied
images in the same visual scheme as Tippy, including the splash screen, and selected
the single-letter tattooed hand as the application icon. The originals remain
untouched in `docs/images`; byte-identical canonical PNG copies are embedded under
`src/Tappy.App/Assets/Branding`.

| Owner-supplied original | Canonical embedded asset | Role | SHA-256 |
|---|---|---|---|
| `docs/images/TAPPY_hand_T.png` | `Assets/Branding/tappy-hand-t.png` | Main-header mascot and source for the application/tray icon | `89329DE6252F28851CD4653548D51B551B3C794A5FFEEA97E931CB6851758D51` |
| `docs/images/TAPPY_hand.png` | `Assets/Branding/tappy-hand.png` | Splash and About mascot | `552AC1BAEAB6623E6327157A66397B8A5C58DDD816BD1ECFB3DD5B0A6AAC03B5` |
| `docs/images/TAPPY_logo.png` | `Assets/Branding/tappy-wordmark.png` | Main-header wordmark | `833DBCEB738E311956C854A85DB9C8B4A8A75354F86CA2CAFDAFD9F09387926F` |

`Assets/Icons/tappy.ico` is a generated 32-bit Windows icon with 16, 20, 24, 32,
40, 48, 64, 96, 128, and 256-pixel frames. `tools/New-TappyIcon.ps1` reproducibly
generates it from `tappy-hand-t.png`; its SHA-256 is
`0BE7C9CFF3A2E4C308912AD37A2826CB5D2B19353BC5149E7EB3B2D746961587`.
Approval covers Tappy product identity and app surfaces; it does not change the
software-license, signing, or binary-release status.

## 2026-09-03 MIDI controller image candidates

Twenty-nine additional Akai, Native Instruments, and Novation controller images
were supplied locally under `docs/images` and remain ignored/untracked. Their exact inventory and review state are in
[CONTROLLER_IMAGE_CANDIDATES.md](CONTROLLER_IMAGE_CANDIDATES.md). The original
APC MINI v1 image is the first locally integrated model derivative; the others
remain visual candidates until exact protocol, hotspot, hardware, and rights gates
are completed.

## 2026-09-18 original Tartarus operator-test asset

The owner requested `PAD IMAGES/RAZER_tartarus RZ07-0103_0100.png` for the
connected original Tartarus. `Assets/Controllers/razer-tartarus-original.png` is
a byte-identical embedded copy (SHA-256
`E6E99B9A512D0CBDA5F724EC49F434B343DCAF5EE1B5BB56EE4CB0090DA1DBF5`).
A render-only viewport at x=320, y=0, width=740, height=880 removes empty margins;
the source file is unmodified. The original black keys, green legends, and
non-addressable surfaces remain as photographed. UI overlays show key presses
and a Tappy bank-indicator preview. A separate status distinguishes that preview
from a pattern confirmed by hardware readback at the last explicit LED sync;
the photo overlay is not a continuous monitor of external lighting changes.
This is a local operator-test integration, not independent image-rights clearance
or approval to distribute a public release. See [Tartarus notes](RAZER_TARTARUS.md).

## 2026-09-21 owner approval for public repository and website assets

For the requested GitHub and Tappy website batch sync, the owner was explicitly
asked whether the newer Targus, Microsoft Number Pad, Tartarus, and Fire photos
were theirs or otherwise approved for public publication. The owner answered:
**"Yes, approved—include them."** This supersedes the local-only publication
restriction for the following selected application derivatives:

- `src/Tappy.App/Assets/Controllers/targus-pauk10u.png`
- `src/Tappy.App/Assets/Controllers/targus-pauk10u-front.png`
- `src/Tappy.App/Assets/Controllers/microsoft-bluetooth-number-pad.png`
- `src/Tappy.App/Assets/Controllers/razer-tartarus-original.png`
- `src/Tappy.App/Assets/Controllers/akai-fire-neutral.png`

The website includes byte-identical copies of the Microsoft, Tartarus, and Fire
application assets as `WEBSITE/dist/assets/microsoft-number-pad.png`,
`razer-tartarus.png`, and `akai-fire.png`. Approval covers these public repository
and website uses. It records the owner's authorization, not an independent
copyright audit, manufacturer endorsement, hardware certification, or a new
software license. Unselected source/reference images under `PAD IMAGES` and
`docs/images` remain protected and ignored; this is not blanket publication of
the raw image collection.
