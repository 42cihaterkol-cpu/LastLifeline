"""
Last Lifeline — İstasyon Arketipleri Blockout Üreticisi (Blender 5.1+)
======================================================================

Eksen ve Dünya Yerleşimi Sözleşmesi (Tek Kural):
- İstasyonlar doğrudan Unity dünya +X koridor eksenine paralel üretilir:
  - Blender +X (Uzun eksen / yanaşma koridoru) -> Unity Dünya +X (0° dönüş!)
  - Blender +Y (Yan derinlik)                  -> Unity Dünya +Z
  - Blender +Z (Yukarı)                        -> Unity Dünya +Y
- FBX Export Ayarı: axis_forward='-Z', axis_up='Y', bake_space_transform=True
- Böylece iki istasyon da Unity sahnesinde Rotation = (0, 0, 0) ile doğrudan yatay +X koridoruna oturur.

İstasyon Arketipleri:
1. Station_BioHub (Ana Koloni / Biyo-Merkez):
   - Uzun kırık beyaz / sıcak gri prizmatik gövde (L = 38m) + -X ucunda 3 kollu radyal merkez.
   - Tren 3 kollu kuleye değil, uzun yan gövdedeki 34m uzunluğundaki `Docking_SideRail` hattına
     paralel yanaşır (12 vagonluk ~30m tren için güvenli pay).
2. Station_DryDock (Uç Sektör / Kuru Rıhtım):
   - İki kollu koyu arduvaz tonlu U-kanal gövde.
   - 10-12 vagonluk tren (~30m) için 36m uzunluğunda, 7.6m iç genişliğinde, ARKASI AÇIK / KLİP-GÜVENLİ
     iç koridor (arka köprü kemeri Z = +5.2m yükseklikten geçer, trenle çakışmaz).
   - İç yan kenarlarda parlak yönlendirme ışığı yuvaları (`GuideLight_*`) ve uçuş hattı dışına
     taşınmış ince anten yer tutucuları (`Antenna_Outer_*`).

Ortak Materyal Slotları (Assets/_Project/Materials/ ile birebir):
- Mat_Hull_OffWhite, Mat_Panel_WarmGrey, Mat_Chassis_DarkSlate, Mat_BioCryo_Cyan,
  Mat_Freight_MutedOrange, Mat_Thruster_Exhaust
- SARI YASAĞI: Hiçbir istasyon paneline parlak sarı (Mat_State_Malfunctioning) atanmaz.
"""

import math
import os
import bpy
import bmesh
from mathutils import Matrix, Vector

# ---------------------------------------------------------------------------
# Kullanıcı Ayarları
# ---------------------------------------------------------------------------
CLEAR_EXISTING_SCENE = True
ARRANGE_PREVIEW_OFFSET = True  # İki istasyonu viewport'ta Y ekseninde ayırır; FBX export'ta kök (0,0,0) olur.
PREVIEW_OFFSET_Y = 26.0
EXPORT_FBX = False             # True yapıldığında her istasyon ayrı FBX olarak EXPORT_DIR altına yazılır.

_SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
EXPORT_DIR = os.path.normpath(os.path.join(_SCRIPT_DIR, "..", "..", "Assets", "_Project", "Models", "Stations"))


# ---------------------------------------------------------------------------
# Ortak Materyal Paleti (Sarı Panel Yasak)
# ---------------------------------------------------------------------------
PALETTE_SPEC = {
    "Mat_Hull_OffWhite":       ((0.894, 0.902, 0.910, 1.0), 0.15, 0.55, None, 0.0),
    "Mat_Panel_WarmGrey":      ((0.682, 0.698, 0.714, 1.0), 0.20, 0.60, None, 0.0),
    "Mat_Chassis_DarkSlate":   ((0.169, 0.196, 0.235, 1.0), 0.45, 0.50, None, 0.0),
    "Mat_BioCryo_Cyan":        ((0.141, 0.722, 0.788, 1.0), 0.10, 0.28, (0.141, 0.722, 0.788, 1.0), 1.4),
    "Mat_Freight_MutedOrange": ((0.788, 0.416, 0.169, 1.0), 0.20, 0.55, None, 0.0),
    "Mat_Turret_DarkAccent":   ((0.208, 0.239, 0.282, 1.0), 0.55, 0.42, None, 0.0),
    "Mat_Thruster_Exhaust":    ((0.361, 0.882, 1.000, 1.0), 0.05, 0.20, (0.361, 0.882, 1.000, 1.0), 2.2),
}


def get_or_create_material(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
    if hasattr(mat, "use_nodes"):
        mat.use_nodes = True

    base_color, metallic, roughness, emission_color, emission_strength = PALETTE_SPEC[name]
    mat.diffuse_color = base_color

    nt = mat.node_tree
    if nt is not None:
        bsdf = None
        for node in nt.nodes:
            if node.type == "BSDF_PRINCIPLED":
                bsdf = node
                break
        if bsdf is not None:
            if "Base Color" in bsdf.inputs:
                bsdf.inputs["Base Color"].default_value = base_color
            if "Metallic" in bsdf.inputs:
                bsdf.inputs["Metallic"].default_value = metallic
            if "Roughness" in bsdf.inputs:
                bsdf.inputs["Roughness"].default_value = roughness
            if emission_color is not None:
                if "Emission Color" in bsdf.inputs:
                    bsdf.inputs["Emission Color"].default_value = emission_color
                if "Emission Strength" in bsdf.inputs:
                    bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def ensure_materials():
    return {name: get_or_create_material(name) for name in PALETTE_SPEC}


# ---------------------------------------------------------------------------
# Sahne & Geometri Yardımcıları
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for col in list(bpy.data.collections):
        bpy.data.collections.remove(col)
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)


def get_or_create_collection(name):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
    return col


def create_root_empty(name, collection, location=(0.0, 0.0, 0.0)):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "PLAIN_AXES"
    empty.empty_display_size = 2.0
    empty.location = Vector(location)
    collection.objects.link(empty)
    return empty


def link_mesh_object(name, bm, material, collection, parent=None, location=(0.0, 0.0, 0.0), smooth=False):
    for face in bm.faces:
        face.smooth = smooth
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(location)
    if material is not None:
        obj.data.materials.append(material)
    collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent
    return obj


def make_beveled_box_bm(size_xyz, center=(0.0, 0.0, 0.0), bevel=0.25, segments=1, taper_top_xy=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size_xyz
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)

    if taper_top_xy is not None:
        tx, ty = taper_top_xy
        for v in bm.verts:
            if v.co.z > 0.0:
                v.co.x *= tx
                v.co.y *= ty

    if bevel > 0.0:
        eff_bevel = min(bevel, min(sx, sy, sz) * 0.25)
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=eff_bevel,
            segments=segments,
            affect="EDGES",
            clamp_overlap=True,
        )

    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    return bm


def make_cylinder_bm(radius, length, axis="X", center=(0.0, 0.0, 0.0), segments=16, bevel_caps=0.08):
    bm = bmesh.new()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segments,
        radius1=radius,
        radius2=radius,
        depth=length,
    )
    if axis == "X":
        bmesh.ops.rotate(bm, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(math.radians(90.0), 3, "Y"), verts=bm.verts)
    elif axis == "Y":
        bmesh.ops.rotate(bm, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(math.radians(90.0), 3, "X"), verts=bm.verts)

    if bevel_caps > 0.0:
        cap_edges = [e for e in bm.edges if len(e.link_faces) == 2 and abs(e.link_faces[0].normal.dot(e.link_faces[1].normal)) < 0.5]
        if cap_edges:
            bmesh.ops.bevel(
                bm,
                geom=cap_edges,
                offset=min(bevel_caps, radius * 0.3, length * 0.2),
                segments=1,
                affect="EDGES",
                clamp_overlap=True,
            )

    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    return bm


# ---------------------------------------------------------------------------
# Arketip 1: Station_BioHub (Uzun Prizmatik Gövde + 3 Kollu Merkez + Yan İskele)
# ---------------------------------------------------------------------------
def build_station_biohub(mats, col, root):
    """
    Ana Koloni / Biyo-Merkez:
    - Ana gövde X boyunca 38m (X: -19m .. +19m), Y boyunca +5.5m merkezde durur ki
      tren Y = 0 koridorunda uzun yan duvardaki `Docking_SideRail` boyunca paralel yanaşabilsin.
    - 3 kollu radyal enerji/iletişim göbeği -X ucunda (X = -24.5m) yer alır.
    """
    hull_y = 6.2  # Ana istasyon gövdesi koridorun +Y (Unity +Z) tarafında durur; tren Y=0'da paralel yanaşır.

    # Uzun kırık beyaz / açık gri prizmatik ana gövde (L = 38m)
    main_hull = make_beveled_box_bm((38.0, 8.4, 6.8), center=(0.0, hull_y, 0.2), bevel=0.75)
    link_mesh_object("BioHub_MainHull", main_hull, mats["Mat_Hull_OffWhite"], col, parent=root)

    # Üst çatı mekanik yürüyüş bandı (sıcak gri)
    roof_deck = make_beveled_box_bm((34.0, 4.6, 1.0), center=(0.5, hull_y, 3.8), bevel=0.25)
    link_mesh_object("BioHub_RoofDeck", roof_deck, mats["Mat_Panel_WarmGrey"], col, parent=root)

    # Gövdeyi bölen 2 koyu arduvaz yapısal kuşak
    for idx, x_pos in enumerate((-6.0, 10.0), start=1):
        band = make_beveled_box_bm((2.6, 8.8, 7.2), center=(x_pos, hull_y, 0.2), bevel=0.30)
        link_mesh_object(f"BioHub_StructBand_{idx:02d}", band, mats["Mat_Chassis_DarkSlate"], col, parent=root)

    # Muted turuncu ve biyo-camgöbeği kimlik şeritleri (geniş sarı YASAK)
    orange_accent = make_beveled_box_bm((11.0, 8.65, 0.75), center=(3.5, hull_y, 1.6), bevel=0.12)
    link_mesh_object("BioHub_IdentityStripe_Orange", orange_accent, mats["Mat_Freight_MutedOrange"], col, parent=root)

    cyan_accent = make_beveled_box_bm((14.0, 8.65, 0.45), center=(-11.5, hull_y, 1.6), bevel=0.08)
    link_mesh_object("BioHub_IdentityStripe_Cyan", cyan_accent, mats["Mat_BioCryo_Cyan"], col, parent=root)

    # -X ucundaki koyu bağlantı yakası ve silindirik boyun
    collar = make_beveled_box_bm((3.2, 6.4, 5.2), center=(-20.2, hull_y, 0.2), bevel=0.45)
    link_mesh_object("BioHub_HubCollar", collar, mats["Mat_Chassis_DarkSlate"], col, parent=root)

    neck = make_cylinder_bm(radius=1.8, length=4.0, axis="X", center=(-23.0, hull_y, 0.2), segments=16, bevel_caps=0.15)
    link_mesh_object("BioHub_HubNeck", neck, mats["Mat_Panel_WarmGrey"], col, parent=root, smooth=True)

    # 3 kollu radyal merkez göbeği (X = -25.8m, Y-Z düzleminde 120° aralıklı)
    hub_core = make_cylinder_bm(radius=2.2, length=3.2, axis="X", center=(-25.8, hull_y, 0.2), segments=18, bevel_caps=0.20)
    link_mesh_object("BioHub_TriHub_Core", hub_core, mats["Mat_Chassis_DarkSlate"], col, parent=root, smooth=True)

    for arm_idx, angle_deg in enumerate((30.0, 150.0, 270.0), start=1):
        rad = math.radians(angle_deg)
        dir_y = math.cos(rad)
        dir_z = math.sin(rad)

        arm_bm = make_beveled_box_bm((2.8, 7.6, 2.2), center=(0.0, 5.4, 0.0), bevel=0.28)
        bmesh.ops.rotate(arm_bm, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(rad, 3, "X"), verts=arm_bm.verts)
        bmesh.ops.translate(arm_bm, vec=Vector((-25.8, hull_y, 0.2)), verts=arm_bm.verts)
        link_mesh_object(f"BioHub_TriHub_Arm_{arm_idx:02d}", arm_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)

        # Kol ucu biyo-camgöbeği sinyal kapağı
        tip_center = Vector((-25.8, hull_y + dir_y * 9.0, 0.2 + dir_z * 9.0))
        tip_bm = make_beveled_box_bm((1.8, 0.9, 1.4), center=(0.0, 0.0, 0.0), bevel=0.12)
        bmesh.ops.rotate(tip_bm, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(rad, 3, "X"), verts=tip_bm.verts)
        bmesh.ops.translate(tip_bm, vec=tip_center, verts=tip_bm.verts)
        link_mesh_object(f"BioHub_TriHub_Tip_{arm_idx:02d}", tip_bm, mats["Mat_BioCryo_Cyan"], col, parent=root)

    # Ayrı isimlendirilmiş 34m yan yanaşma rayı: Docking_SideRail (12 vagon ~30m için güvenli)
    rail_y = 1.65  # Koridor merkezinden (Y=0) 1.65m kenarda; 1.3m genişlikteki tren temiz yanaşır.
    rail_bm = make_beveled_box_bm((34.0, 1.1, 1.1), center=(0.0, rail_y, -0.35), bevel=0.15)
    docking_rail = link_mesh_object("Docking_SideRail", rail_bm, mats["Mat_Chassis_DarkSlate"], col, parent=root)

    # Yanaşma rayı boyunca 6 adet kenetlenme köprüsü + camgöbeği hizalama ışığı
    for idx, x_pos in enumerate((-15.0, -9.0, -3.0, 3.0, 9.0, 15.0), start=1):
        pylon = make_beveled_box_bm((1.1, 1.6, 1.3), center=(x_pos, rail_y + 0.85, -0.20), bevel=0.12)
        link_mesh_object(f"Docking_SideRail_Pylon_{idx:02d}", pylon, mats["Mat_Panel_WarmGrey"], col, parent=docking_rail)

        light = make_beveled_box_bm((2.4, 0.22, 0.26), center=(x_pos, rail_y - 0.56, 0.10), bevel=0.04)
        link_mesh_object(f"Docking_SideRail_GuideLight_{idx:02d}", light, mats["Mat_BioCryo_Cyan"], col, parent=docking_rail)


# ---------------------------------------------------------------------------
# Arketip 2: Station_DryDock (İki Kollu Koyu Arduvaz U-Kanal, Arkası Açık)
# ---------------------------------------------------------------------------
def build_station_drydock(mats, col, root):
    """
    Uç Sektör / Kuru Rıhtım:
    - İki paralel ağır koyu arduvaz kol (X: -18m .. +18m => 36m güvenli iç koridor; 10-12 vagon ~30m sığar).
    - İç koridor net genişliği: 7.6m (Y: -3.8m .. +3.8m).
    - ARKASI AÇIK / KLİP-GÜVENLİ: -X ucunda treni engelleyen kapalı arka duvar YOKTUR.
      İki kolu birleştiren üst bakım kemeri (Gantry) Z = +5.2m yükseklikten ve alt omurga Z = -3.4m
      derinlikten geçer; tren koridordan güvenle geçebilir veya tam ortada durabilir.
    """
    corridor_len = 36.0
    arm_center_y = 5.8   # Kol iç yüzeyi: 5.8 - 2.0 = 3.8m -> toplam net iç açıklık 7.6m
    arm_width_y = 4.0
    arm_height_z = 4.2

    for side, tag in ((-1.0, "Left"), (1.0, "Right")):
        y_c = side * arm_center_y

        # Ana koyu arduvaz rıhtım kolu
        arm_bm = make_beveled_box_bm((corridor_len, arm_width_y, arm_height_z), center=(0.0, y_c, 0.0), bevel=0.40)
        link_mesh_object(f"DryDock_Arm_{tag}", arm_bm, mats["Mat_Chassis_DarkSlate"], col, parent=root)

        # Üst zırh plakası (sıcak gri kontrast)
        plate_bm = make_beveled_box_bm((corridor_len - 4.0, 2.2, 0.55), center=(-1.0, y_c + side * 0.35, 2.25), bevel=0.15)
        link_mesh_object(f"DryDock_TopPlate_{tag}", plate_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)

        # Arka dış genişleme podu (referanstaki geniş arka omuzlar, uçuş hattı dışında)
        shoulder_bm = make_beveled_box_bm((11.0, 3.2, 4.8), center=(-13.0, y_c + side * 2.8, 0.4), bevel=0.45)
        link_mesh_object(f"DryDock_RearPod_{tag}", shoulder_bm, mats["Mat_Turret_DarkAccent"], col, parent=root)

        # Muted turuncu dış endüstriyel aksan şeridi
        stripe_bm = make_beveled_box_bm((8.0, 0.30, 0.65), center=(8.0, y_c + side * (arm_width_y * 0.5 + 0.05), 0.8), bevel=0.06)
        link_mesh_object(f"DryDock_OrangeAccent_{tag}", stripe_bm, mats["Mat_Freight_MutedOrange"], col, parent=root)

        # İç yan kenar boyunca 6 parlak yönlendirme ışığı yuvası (GuideLight_*)
        inner_y = side * (arm_center_y - arm_width_y * 0.5 - 0.08)
        for idx, x_pos in enumerate((-14.0, -8.4, -2.8, 2.8, 8.4, 14.0), start=1):
            housing = make_beveled_box_bm((1.8, 0.32, 0.46), center=(x_pos, inner_y + side * 0.12, 0.4), bevel=0.05)
            link_mesh_object(f"GuideLight_Housing_{tag}_{idx:02d}", housing, mats["Mat_Panel_WarmGrey"], col, parent=root)

            glow = make_beveled_box_bm((1.4, 0.18, 0.24), center=(x_pos, inner_y - side * 0.02, 0.4), bevel=0.03)
            link_mesh_object(f"GuideLight_{tag}_{idx:02d}", glow, mats["Mat_Thruster_Exhaust"], col, parent=root)

        # Uçuş hattı dışına taşınmış ince anten yer tutucuları (arka dış omuzlarda + ön dış uçta)
        ant_rear = make_cylinder_bm(radius=0.10, length=5.2, axis="X", center=(-20.6, y_c + side * 3.8, 1.4), segments=10, bevel_caps=0.02)
        link_mesh_object(f"Antenna_Outer_Rear_{tag}", ant_rear, mats["Mat_Panel_WarmGrey"], col, parent=root, smooth=True)

        ant_front = make_cylinder_bm(radius=0.09, length=4.2, axis="X", center=(19.8, y_c + side * 1.4, -0.4), segments=10, bevel_caps=0.02)
        link_mesh_object(f"Antenna_Outer_Front_{tag}", ant_front, mats["Mat_Panel_WarmGrey"], col, parent=root, smooth=True)

    # Arka uçta açık geçitli üst bakım kemeri (Z = +5.2m -> tren yüksekliği ~1.2m için klip-güvenli!)
    gantry_top = make_beveled_box_bm((4.8, 15.6, 1.6), center=(-14.5, 0.0, 5.2), bevel=0.28)
    link_mesh_object("DryDock_RearGantry_Top", gantry_top, mats["Mat_Chassis_DarkSlate"], col, parent=root)

    # Üst kemer kontrol kulesi (komuta kubbesi yer tutucusu)
    control_pod = make_beveled_box_bm((3.6, 4.4, 1.8), center=(-14.5, 4.8, 6.6), bevel=0.35, taper_top_xy=(0.82, 0.82))
    link_mesh_object("DryDock_ControlBridge", control_pod, mats["Mat_Panel_WarmGrey"], col, parent=root)

    # Alt yapısal bağlantı kirişi (Z = -3.4m -> tren altından güvenle geçer)
    gantry_bot = make_beveled_box_bm((5.2, 13.8, 1.2), center=(-14.5, 0.0, -3.4), bevel=0.22)
    link_mesh_object("DryDock_RearGantry_Bottom", gantry_bot, mats["Mat_Chassis_DarkSlate"], col, parent=root)


# ---------------------------------------------------------------------------
# Opsiyonel Güvenli FBX Dışa Aktarım (Blender 5.1 Uyumlu)
# ---------------------------------------------------------------------------
def safe_export_fbx(filepath, **kwargs):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    valid_props = set(bpy.ops.export_scene.fbx.get_rna_type().properties.keys())
    filtered = {k: v for k, v in kwargs.items() if k in valid_props}
    bpy.ops.export_scene.fbx(filepath=filepath, **filtered)


def export_collection_fbx(col, root_obj, filename):
    saved_loc = root_obj.location.copy()
    root_obj.location = Vector((0.0, 0.0, 0.0))
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    for obj in col.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root_obj

    out_path = os.path.join(EXPORT_DIR, filename)
    safe_export_fbx(
        out_path,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_space_transform=True,
        bake_space_transform=True,
        object_types={"EMPTY", "MESH"},
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
    )

    root_obj.location = saved_loc
    bpy.context.view_layer.update()
    print(f"[LastLifeline] Exported FBX -> {out_path}")


# ---------------------------------------------------------------------------
# Ana Giriş Noktası
# ---------------------------------------------------------------------------
def build_all_stations():
    if CLEAR_EXISTING_SCENE:
        clear_scene()

    mats = ensure_materials()

    col_bio = get_or_create_collection("01_Station_BioHub")
    root_bio = create_root_empty("Station_BioHub_Root", col_bio, location=(0.0, 0.0, 0.0))
    build_station_biohub(mats, col_bio, root_bio)

    col_dry = get_or_create_collection("02_Station_DryDock")
    dry_y = -PREVIEW_OFFSET_Y if ARRANGE_PREVIEW_OFFSET else 0.0
    root_dry = create_root_empty("Station_DryDock_Root", col_dry, location=(0.0, dry_y, 0.0))
    build_station_drydock(mats, col_dry, root_dry)

    if EXPORT_FBX:
        export_collection_fbx(col_bio, root_bio, "SM_Station_BioHub.fbx")
        export_collection_fbx(col_dry, root_dry, "SM_Station_DryDock.fbx")

    print("[LastLifeline] 2 istasyon arketipi oluşturuldu. (Yanaşma koridoru doğrudan Unity +X ekseninde)")


if __name__ == "__main__":
    build_all_stations()
