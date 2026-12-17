#!/usr/bin/env python3
"""
Generate the 11 HOLLOWVEIL environment OBJ modules (original geometry, no ripped assets).

These replace the Drive OBJ set for build purposes: same location list, same major
structural forms (gate, lightwell, sealed wings, drums, drying gallery, sealed flats,
generator/Gangu, stairwell+manual lift, anomalous ninth, boiler, mid-floor gallery),
named objects, MTL material groups in the canon palette. NO red materials anywhere -
red belongs to Bai Sushumna, the diyas and sindoor/blood marks only.

Output: unity/source/Assets/Art/Environment/Modules/*.obj (+ one shared .mtl per file)
Unity imports .obj natively; BuildHyperRealChawl instantiates them with MeshColliders.
"""
import os

OUT = "unity/source/Assets/Art/Environment/Modules"

MATERIALS = {
    "lime_plaster": (0.86, 0.83, 0.75),
    "wet_concrete": (0.29, 0.31, 0.28),
    "monsoon_moss": (0.13, 0.20, 0.16),
    "rusted_iron": (0.20, 0.19, 0.18),
    "teakwood": (0.32, 0.22, 0.14),
    "brass": (0.55, 0.42, 0.20),
    "wet_asphalt": (0.16, 0.17, 0.16),
    "cotton_neutral": (0.72, 0.70, 0.64),
    "cotton_white": (0.88, 0.87, 0.82),
    "sodium_glass": (0.79, 0.54, 0.23),
}


class Obj:
    def __init__(self, name):
        self.name = name
        self.v = []
        self.vn = []
        self.vt = []
        self.lines = [f"# HOLLOWVEIL original environment module: {name}", f"mtllib {name}.mtl"]
        self._normal_cache = {}

    def _n(self, nx, ny, nz):
        key = (nx, ny, nz)
        if key not in self._normal_cache:
            self.vn.append(key)
            self._normal_cache[key] = len(self.vn)
        return self._normal_cache[key]

    def box(self, obj_name, cx, cy, cz, sx, sy, sz, mat):
        """Axis-aligned box with per-face normals and 0..1 UVs per face."""
        x0, x1 = cx - sx / 2, cx + sx / 2
        y0, y1 = cy - sy / 2, cy + sy / 2
        z0, z1 = cz - sz / 2, cz + sz / 2
        corners = {
            "000": (x0, y0, z0), "100": (x1, y0, z0), "110": (x1, y1, z0), "010": (x0, y1, z0),
            "001": (x0, y0, z1), "101": (x1, y0, z1), "111": (x1, y1, z1), "011": (x0, y1, z1),
        }
        faces = [
            (("001", "101", "111", "011"), (0, 0, 1)),    # +Z
            (("100", "000", "010", "110"), (0, 0, -1)),   # -Z
            (("101", "100", "110", "111"), (1, 0, 0)),    # +X
            (("000", "001", "011", "010"), (-1, 0, 0)),   # -X
            (("011", "111", "110", "010"), (0, 1, 0)),    # +Y
            (("000", "100", "101", "001"), (0, -1, 0)),   # -Y
        ]
        self.lines.append(f"o {obj_name}")
        self.lines.append(f"usemtl {mat}")
        uv_base = len(self.vt)
        for uv in [(0, 0), (1, 0), (1, 1), (0, 1)]:
            self.vt.append(uv)
        for keys, n in faces:
            ni = self._n(*n)
            idx = []
            for k in keys:
                self.v.append(corners[k])
                idx.append(len(self.v))
            for i, vi in enumerate(idx):
                pass
            self.lines.append(
                "f " + " ".join(f"{vi}/{uv_base + i + 1}/{ni}" for i, vi in enumerate(idx))
            )

    def write(self):
        os.makedirs(OUT, exist_ok=True)
        obj_path = os.path.join(OUT, self.name + ".obj")
        with open(obj_path, "w") as f:
            for v in self.v:
                f.write(f"v {v[0]:.3f} {v[1]:.3f} {v[2]:.3f}\n")
            for t in self.vt:
                f.write(f"vt {t[0]:.2f} {t[1]:.2f}\n")
            for n in self.vn:
                f.write(f"vn {n[0]} {n[1]} {n[2]}\n")
            for line in self.lines:
                if line.startswith("#") or line.startswith("mtllib") or line.startswith("o ") or line.startswith("usemtl") or line.startswith("f "):
                    f.write(line + "\n")
        mtl_path = os.path.join(OUT, self.name + ".mtl")
        with open(mtl_path, "w") as f:
            for name, (r, g, b) in MATERIALS.items():
                f.write(f"newmtl {name}\nKd {r:.3f} {g:.3f} {b:.3f}\nKa 0.05 0.05 0.05\nKs 0.04 0.04 0.04\nNs 12\n\n")
        print(f"{self.name}: {len(self.v)} verts -> {obj_path}")


def gallery(obj, prefix, y, doors=True, sealed=False):
    """One gallery level: slab ring segments, outer wall, railing, doors."""
    obj.box(f"{prefix}_Slab_N", 0, y, 8, 20, 0.15, 2.2, "wet_concrete")
    obj.box(f"{prefix}_Slab_S", 0, y, -8, 20, 0.15, 2.2, "wet_concrete")
    obj.box(f"{prefix}_Slab_E", 10, y, 0, 2.2, 0.15, 16, "wet_concrete")
    obj.box(f"{prefix}_Slab_W", -10, y, 0, 2.2, 0.15, 16, "wet_concrete")
    obj.box(f"{prefix}_OuterWall_N", 0, y + 1.6, 9.1, 20, 3.2, 0.25, "lime_plaster")
    obj.box(f"{prefix}_OuterWall_S", 0, y + 1.6, -9.1, 20, 3.2, 0.25, "lime_plaster")
    obj.box(f"{prefix}_Railing_N", 0, y + 0.55, 6.9, 20, 0.08, 0.08, "rusted_iron")
    if doors:
        for i, dx in enumerate([-7.5, -5, -2.5, 2.5, 5, 7.5]):
            mat = "teakwood"
            obj.box(f"{prefix}_Door_{i + 1}", dx, y + 1.05, 8.95, 0.95, 2.1, 0.09, mat)
            if sealed:
                obj.box(f"{prefix}_Door_{i + 1}_Crossbar", dx, y + 1.1, 9.02, 1.1, 0.12, 0.05, "rusted_iron")
                obj.box(f"{prefix}_Door_{i + 1}_Padlock", dx + 0.3, y + 0.85, 9.05, 0.14, 0.18, 0.06, "brass")


def gate_module():
    o = Obj("HV_Saraswati_Chawl_ReferenceMatched_Gate")
    o.box("Gate_Portal_L", -3.4, 2.2, 0, 0.7, 4.4, 0.7, "wet_concrete")
    o.box("Gate_Portal_R", 3.4, 2.2, 0, 0.7, 4.4, 0.7, "wet_concrete")
    o.box("Gate_Lintel", 0, 4.6, 0, 7.5, 0.9, 0.6, "lime_plaster")
    o.box("Gate_SignBoard_Marathi", 0, 4.6, 0.35, 5.2, 0.7, 0.06, "teakwood")
    o.box("IronLatticeGate_L", -1.6, 1.5, 0, 3.0, 3.0, 0.08, "rusted_iron")
    o.box("IronLatticeGate_R", 1.6, 1.5, 0, 3.0, 3.0, 0.08, "rusted_iron")
    o.box("Facade_Floor1", -8, 1.6, -2.5, 5, 3.2, 0.4, "lime_plaster")
    o.box("Facade_Floor2", -8, 4.8, -2.5, 5, 3.2, 0.4, "lime_plaster")
    o.box("Facade_Floor3", -8, 8.0, -2.5, 5, 3.2, 0.4, "lime_plaster")
    o.box("Facade_Floor4", -8, 11.2, -2.5, 5, 3.2, 0.4, "lime_plaster")
    o.box("WatchmanChair_EmptyWarm", 2.6, 0.45, 1.2, 0.55, 0.9, 0.55, "teakwood")
    o.box("Gali_Asphalt", 0, -0.05, -8, 9, 0.1, 16, "wet_asphalt")
    o.box("Gali_TapQueue_Platform", -3.5, 0.25, -7, 1.6, 0.5, 1.2, "wet_concrete")
    o.box("Threshold_Stone", 0, 0.06, 0.9, 6.5, 0.12, 1.4, "wet_concrete")
    o.write()


def lobby_module():
    o = Obj("HV_Location_Lobby_Central_Lightwell")
    o.box("Lobby_Floor", 0, -0.05, 0, 22, 0.1, 18, "wet_concrete")
    for lvl in range(4):
        gallery(o, f"Lightwell_Level{lvl + 1}", lvl * 3.2 + 3.2)
    o.box("Watchman_Booth", -8.5, 1.3, -6.5, 2.6, 2.6, 2.2, "teakwood")
    o.box("Register_Desk", -6.2, 0.55, -4.6, 1.8, 1.1, 0.8, "teakwood")
    o.box("Register_Ledger", -6.2, 1.14, -4.6, 0.8, 0.08, 0.55, "lime_plaster")
    o.box("KeyBoard_87Hooks", -5.2, 1.6, -5.35, 0.9, 1.1, 0.08, "teakwood")
    o.box("LiftShaft_Frame", -8.6, 5, 3.8, 2.4, 10, 2.4, "rusted_iron")
    o.box("Stair_Foot", -12.6, 0.4, -6, 2.2, 0.8, 6, "wet_concrete")
    o.box("Lightwell_RainCurtain_Plane", 0, 7, 0, 17, 14, 0.02, "monsoon_moss")
    o.write()


def sealed_wing(name, floor_label, sealed=True, drums=False, saris=False, generator=False):
    o = Obj(name)
    gallery(o, floor_label, 0, doors=True, sealed=sealed)
    if drums:
        for i, (x, z) in enumerate([(6, 6.8), (7.2, 6.8), (6.6, 5.4)]):
            o.box(f"WaterDrum_{i + 1}", x, 0.55, z, 0.9, 1.1, 0.9, "rusted_iron")
        o.box("BrassTap_Wall", 5.2, 0.9, 8.9, 0.18, 0.3, 0.12, "brass")
        o.box("Puddle_Decal_1", 6.4, 0.09, 6.2, 2.2, 0.02, 1.4, "monsoon_moss")
    if saris:
        o.box("Clothesline_1", 0, 2.15, 6.9, 7.5, 0.04, 0.04, "rusted_iron")
        for i, x in enumerate([-3, -1.5, 0, 1.5, 3]):
            o.box(f"Sari_Neutral_{i + 1}", x, 1.55, 6.9, 1.1, 1.3, 0.04, "cotton_neutral" if i % 2 else "cotton_white")
    if generator:
        o.box("Generator_Body", 6.5, 0.55, -6.5, 2.3, 1.1, 1.1, "rusted_iron")
        o.box("Generator_ControlBox", 5.2, 1.0, -6.5, 0.5, 0.9, 0.7, "brass")
        o.box("Gangu_Cot", 8.6, 0.35, -4, 1.0, 0.5, 2.2, "cotton_neutral")
        o.box("Gangu_TinTrunk", 7.6, 0.3, -5.2, 0.9, 0.6, 0.55, "rusted_iron")
        o.box("Gangu_Radio", 8.4, 0.85, -4, 0.55, 0.35, 0.25, "teakwood")
        o.box("Partition_Curtain", 7.6, 1.4, -5.6, 0.05, 2.4, 1.8, "cotton_neutral")
    o.write()


def stair_lift_module():
    o = Obj("HV_Location_Chawl_Stairwell_Manual_Lift")
    for f in range(8):
        y = f * 3.2
        for s in range(8):
            o.box(f"StairUp_F{f + 1}_{s + 1}", -2, y + 0.2 * s + 0.1, -6 + s * 0.65, 2.4, 0.2, 0.7, "wet_concrete")
            o.box(f"StairDown_F{f + 1}_{s + 1}", -2, y + 1.6 + 0.2 * s + 0.1, 0.2 - s * 0.65, 2.4, 0.2, 0.7, "wet_concrete")
        o.box(f"Landing_F{f + 1}", -2, y + 3.1, 0, 3, 0.15, 3, "wet_concrete")
    o.box("LiftShaft", 2.5, 13, 0, 2.4, 26, 2.4, "rusted_iron")
    o.box("LiftCab_Ground", 2.5, 1.15, 0, 1.9, 2.3, 1.9, "rusted_iron")
    o.box("LiftGate_Collapsible_L", 2.2, 1.15, 1.0, 0.5, 2.1, 0.06, "brass")
    o.box("LiftGate_Collapsible_R", 2.8, 1.15, 1.0, 0.5, 2.1, 0.06, "brass")
    o.box("LiftPanel_Brass_1to8", 3.25, 1.3, 0.95, 0.28, 0.75, 0.05, "brass")
    o.box("FluorescentTube_Stair_Flicker", -2, 2.9, -2, 1.6, 0.08, 0.18, "sodium_glass")
    o.write()


def ninth_module():
    o = Obj("HV_Location_Anomalous_Ninth_Floor")
    gallery(o, "NinthFloor_17Doors", 0, doors=True, sealed=False)
    # 17 doors where the plan says 11: extra impossible doors on the side walls
    for i in range(6):
        o.box(f"ImpossibleDoor_Extra_{i + 1}", 10.95, 1.05, -6 + i * 2.2, 0.09, 2.1, 0.95, "teakwood")
    o.box("Stencil_Nine_On_Wall", 0, 2.2, 9.25, 1.0, 1.0, 0.03, "wet_concrete")
    o.box("Room903_Door", 0, 1.05, 10.6, 1.1, 2.1, 0.09, "teakwood")
    o.box("Room903_SewingMachine", -2.4, 0.55, 13.5, 1.1, 1.1, 0.6, "rusted_iron")
    o.box("Room903_Shelf", 2.2, 1.15, 14.8, 1.6, 0.08, 0.4, "teakwood")
    for i in range(7):
        o.box(f"Diya_{i + 1}_Of_7", -1.8 + i * 0.6, 1.25, 14.75, 0.22, 0.12, 0.22, "brass")
    o.write()


def boiler_module():
    o = Obj("HV_Location_Boiler_Room")
    o.box("Boiler_Body", 0, 1.3, -3, 3.2, 2.6, 2.2, "rusted_iron")
    o.box("Boiler_Gauge_Brass", 0.8, 1.9, -1.85, 0.35, 0.35, 0.08, "brass")
    for i in range(4):
        o.box(f"PipeManifold_{i + 1}", -2 + i * 0.5, 3.1, -3.5, 0.22, 1.8, 0.22, "rusted_iron")
    for i in range(3):
        o.box(f"FuelCan_{i + 1}", 3.4, 0.4, -1 + i * 0.9, 0.55, 0.8, 0.4, "rusted_iron")
    o.box("BoilerRoom_Floor_Wet", 0, -0.05, 0, 10, 0.1, 9, "wet_concrete")
    o.box("Puddle_Decal_Boiler", 1.5, 0.03, 0.5, 2.6, 0.02, 1.8, "monsoon_moss")
    o.write()


def main():
    gate_module()
    lobby_module()
    sealed_wing("HV_Location_Floor2_Sealed_Wing", "Floor2", sealed=True)
    sealed_wing("HV_Location_Floor4_Water_Drums", "Floor4", drums=True)
    sealed_wing("HV_Location_Floor5_Drying_Gallery", "Floor5", saris=True)
    sealed_wing("HV_Location_Floor7_Sealed_Flats", "Floor7", sealed=True)
    sealed_wing("HV_Location_Floor8_Generator_Gangu", "Floor8", generator=True)
    stair_lift_module()
    ninth_module()
    boiler_module()
    o = Obj("HV_Location_Typical_Midfloor_Gallery")
    gallery(o, "Midfloor", 0, doors=True, sealed=False)
    for i, x in enumerate([-6, -3, 0, 3, 6]):
        o.box(f"GalleryProp_Trunk_{i + 1}", x, 0.3, 7.6, 0.8, 0.6, 0.5, "rusted_iron" if i % 2 else "teakwood")
    o.box("FuseBox_Gallery", 8.5, 1.7, 8.95, 0.5, 0.7, 0.12, "rusted_iron")
    o.box("CeilingConduit_Gallery", 0, 3.0, 8.6, 18, 0.08, 0.12, "rusted_iron")
    o.write()
    print("11 modules done (gate counted separately in file list).")


if __name__ == "__main__":
    main()
