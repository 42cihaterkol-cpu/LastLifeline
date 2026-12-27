"""
Last Lifeline — Modüler Vagon & Kokpit Blockout Üreticisi (Blender 5.1+)
=======================================================================

Eksen ve Ölçek Sözleşmesi (Unity <-> Blender):
- Blender Modelleme Ekseni: İleri (Burun) = +Y | Yukarı = +Z | Sağ = +X
- FBX Export Ayarı        : axis_forward='-Z', axis_up='Y', bake_space_transform=True
- Unity Sonuç Ekseni      : Lokal İleri (Mavi Ok) = +Z | Yukarı = +Y | Sağ = +X
  (Unity tarafında ShipController / ModuleView Y=90° uygulayarak +Z burnu dünya +X koridoruna hizalar.)
- Kök Pivot (Origin)      : (0, 0, 0) — eski Module_Base (0.5, 0.35, 0.5) ofseti YOKTUR.
- Vagon Ölçüleri          : Boy (Unity Z / Blender Y) = 1.85m - 2.08m (spacing = 2.5m içinde temiz kuplaj boşluğu),
                            Genişlik = 1.14m - 1.28m, Yükseklik = 0.96m - 1.06m.

Ortak Materyal Slotları (Assets/_Project/Materials/ ile birebir):
- Mat_Hull_OffWhite, Mat_Panel_WarmGrey, Mat_Chassis_DarkSlate, Mat_BioCryo_Cyan,
  Mat_Freight_MutedOrange, Mat_Passenger_WarmWindow, Mat_Turret_DarkAccent, Mat_Thruster_Exhaust
- SARI YASAĞI: Mat_State_Malfunctioning hiçbir blockout gövdesine atanmaz.

Kullanım:
1. Blender 5.1 -> Scripting sekmesinde açıp "Run Script" ile çalıştırın.
2. İnceleme/manuel düzenleme sonrası toplu FBX almak için EXPORT_FBX = True yapıp tekrar çalıştırın.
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
ARRANGE_PREVIEW_ROW = True   # Viewport'ta 7 vagonu yan yana dizer; FBX export sırasında kök geçici (0,0,0) yapılır.
PREVIEW_SPACING_X = 2.4      # Yan yana inceleme aralığı (metre)
EXPORT_FBX = False           # True yapıldığında her koleksiyon ayrı FBX olarak EXPORT_DIR altına yazılır.

_SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
EXPORT_DIR = os.path.normpath(os.path.join(_SCRIPT_DIR, "..", "..", "Assets", "_Project", "Models", "Wagons"))


# ---------------------------------------------------------------------------
# Ortak Materyal Paleti (Docs/VisualStyle_LastLifeline.md)
# ---------------------------------------------------------------------------
PALETTE_SPEC = {
    "Mat_Hull_OffWhite":        ((0.894, 0.902, 0.910, 1.0), 0.15, 0.55, None, 0.0),
    "Mat_Panel_WarmGrey":       ((0.682, 0.698, 0.714, 1.0), 0.20, 0.60, None, 0.0),
    "Mat_Chassis_DarkSlate":    ((0.169, 0.196, 0.235, 1.0), 0.45, 0.50, None, 0.0),
    "Mat_BioCryo_Cyan":         ((0.141, 0.722, 0.788, 1.0), 0.10, 0.28, (0.141, 0.722, 0.788, 1.0), 1.4),
    "Mat_Freight_MutedOrange":  ((0.788, 0.416, 0.169, 1.0), 0.20, 0.55, None, 0.0),
    "Mat_Passenger_WarmWindow": ((0.949, 0.788, 0.541, 1.0), 0.05, 0.25, (0.949, 0.788, 0.541, 1.0), 1.3),
    "Mat_Turret_DarkAccent":    ((0.208, 0.239, 0.282, 1.0), 0.55, 0.42, None, 0.0),
    "Mat_Thruster_Exhaust":     ((0.361, 0.882, 1.000, 1.0), 0.05, 0.20, (0.361, 0.882, 1.000, 1.0), 2.4),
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
# Sahne & Koleksiyon Yardımcıları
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
    empty.empty_display_size = 0.35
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


# ---------------------------------------------------------------------------
# Temiz BMesh Geometri Yardımcıları (Blender 5.1 Uyumlu)
# ---------------------------------------------------------------------------
def make_beveled_box_bm(size_xyz, center=(0.0, 0.0, 0.0), bevel=0.03, segments=1, taper_top_xy=None):
    """Pahlı kutu üretir. taper_top_xy=(scale_x, scale_y) verilirse üst yüzeyi daraltır."""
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
        max_bevel = min(sx, sy, sz) * 0.32
        eff_bevel = min(bevel, max_bevel)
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


def make_cylinder_bm(radius, length, axis="Y", center=(0.0, 0.0, 0.0), segments=16, bevel_caps=0.015):
    """İstenen eksene ('X', 'Y', 'Z') hizalı silindir üretir."""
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
    if axis == "Y":
        bmesh.ops.rotate(bm, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(math.radians(90.0), 3, "X"), verts=bm.verts)
    elif axis == "X":
        bmesh.ops.rotate(bm, cent=(0.0, 0.0, 0.0), matrix=Matrix.Rotation(math.radians(90.0), 3, "Y"), verts=bm.verts)

    if bevel_caps > 0.0:
        cap_edges = [e for e in bm.edges if len(e.link_faces) == 2 and abs(e.link_faces[0].normal.dot(e.link_faces[1].normal)) < 0.5]
        if cap_edges:
            bmesh.ops.bevel(
                bm,
                geom=cap_edges,
                offset=min(bevel_caps, radius * 0.35, length * 0.2),
                segments=1,
                affect="EDGES",
                clamp_overlap=True,
            )

    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    return bm


def make_sloped_nose_bm(size_xyz, center=(0.0, 0.0, 0.0), nose_taper_x=0.68, nose_drop_z=0.22, bevel=0.03):
    """+Y yönüne doğru eğimli zırhlı lokomotif burnu üretir."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size_xyz
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)

    for v in bm.verts:
        if v.co.y > 0.0:
            v.co.x *= nose_taper_x
            if v.co.z > 0.0:
                v.co.z -= sz * nose_drop_z
                v.co.y -= sy * 0.08
            else:
                v.co.z += sz * 0.08

    if bevel > 0.0:
        bmesh.ops.bevel(
            bm,
            geom=list(bm.edges),
            offset=min(bevel, min(sx, sy, sz) * 0.25),
            segments=1,
            affect="EDGES",
            clamp_overlap=True,
        )

    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    return bm


# ---------------------------------------------------------------------------
# Ortak Alt Şasi + Açıkta Duran %20 Kenetlenme Çeneleri
# ---------------------------------------------------------------------------
def build_coupler(name, y_dir, y_base, mats, col, parent):
    """
    Açıkta duran kalın mekanik kenetlenme çenesi.
    y_dir = +1 (Coupler_Front) veya -1 (Coupler_Rear).
    Toplam uzantı: y_base'den itibaren ~0.18m (+Y veya -Y).
    """
    bm = bmesh.new()

    # Taban bağlantı yakası
    collar = make_beveled_box_bm((0.46, 0.08, 0.24), center=(0.0, y_base + y_dir * 0.04, -0.18), bevel=0.015)
    # Sol ve sağ kalın mekanik çene kolları (ortada görünür boşluk bırakır)
    jaw_l = make_beveled_box_bm((0.11, 0.14, 0.20), center=(-0.15, y_base + y_dir * 0.11, -0.18), bevel=0.015)
    jaw_r = make_beveled_box_bm((0.11, 0.14, 0.20), center=(0.15, y_base + y_dir * 0.11, -0.18), bevel=0.015)
    # Ortadaki kilit pimi
    pin = make_beveled_box_bm((0.18, 0.06, 0.09), center=(0.0, y_base + y_dir * 0.14, -0.18), bevel=0.01)

    for sub in (collar, jaw_l, jaw_r, pin):
        tmp_mesh = bpy.data.meshes.new("_tmp_coupler")
        sub.to_mesh(tmp_mesh)
        sub.free()
        bm.from_mesh(tmp_mesh)
        bpy.data.meshes.remove(tmp_mesh)

    return link_mesh_object(name, bm, mats["Mat_Chassis_DarkSlate"], col, parent=parent)


def build_shared_chassis(prefix, mats, col, parent, body_len=1.60, body_width=1.12, add_front_coupler=True, add_rear_coupler=True):
    """
    Ortak pahlı koyu alt şasi + yan tampon rayları + ön/arka açık kenetlenme çeneleri.
    body_len = 1.60m + iki uçta 0.18m'lik çeneler => toplam ~1.96m (spacing=2.5m için ideal).
    """
    # Alt ana şasi kirişi
    chassis_bm = make_beveled_box_bm((body_width * 0.94, body_len, 0.26), center=(0.0, 0.0, -0.22), bevel=0.025)
    link_mesh_object(f"{prefix}_Chassis", chassis_bm, mats["Mat_Chassis_DarkSlate"], col, parent=parent)

    # Sol / sağ alt yan zırh etekleri
    for side, tag in ((-1.0, "L"), (1.0, "R")):
        skirt_bm = make_beveled_box_bm(
            (0.10, body_len * 0.88, 0.18),
            center=(side * (body_width * 0.50), 0.0, -0.17),
            bevel=0.02,
        )
        link_mesh_object(f"{prefix}_SideSkirt_{tag}", skirt_bm, mats["Mat_Panel_WarmGrey"], col, parent=parent)

    half_len = body_len * 0.5
    if add_front_coupler:
        build_coupler(f"{prefix}_Coupler_Front", +1.0, +half_len, mats, col, parent)
    if add_rear_coupler:
        build_coupler(f"{prefix}_Coupler_Rear", -1.0, -half_len, mats, col, parent)


# ---------------------------------------------------------------------------
# 7 Vagon Modülü Blockout Üreticileri
# ---------------------------------------------------------------------------
def build_01_hull(mats, col, root):
    """01_Hull (Kokpit): Eğimli zırhlı burun + koyu cam şeridi yuvası (L ~ 2.08m, W ~ 1.22m, H ~ 1.00m)."""
    build_shared_chassis("Hull", mats, col, root, body_len=1.68, body_width=1.14, add_front_coupler=False, add_rear_coupler=True)

    # Arka gövde bloğu
    rear_bm = make_beveled_box_bm((1.12, 1.02, 0.56), center=(0.0, -0.32, 0.16), bevel=0.04, taper_top_xy=(0.88, 0.95))
    link_mesh_object("Hull_Body_Rear", rear_bm, mats["Mat_Hull_OffWhite"], col, parent=root)

    # Eğimli zırhlı burun (+Y'ye +1.06m'ye kadar uzanır; arka çene -1.02m -> toplam ~2.08m)
    nose_bm = make_sloped_nose_bm((1.06, 0.92, 0.52), center=(0.0, 0.60, 0.12), nose_taper_x=0.62, nose_drop_z=0.30, bevel=0.035)
    link_mesh_object("Hull_Nose_Armor", nose_bm, mats["Mat_Hull_OffWhite"], col, parent=root)

    # Koyu köprü cam şeridi yuvası (üst ön köprü)
    visor_bm = make_beveled_box_bm((0.76, 0.34, 0.16), center=(0.0, 0.36, 0.34), bevel=0.02, taper_top_xy=(0.86, 0.80))
    link_mesh_object("Hull_Bridge_Visor", visor_bm, mats["Mat_Chassis_DarkSlate"], col, parent=root)

    # Yan arka destek podları (referanstaki lokomotif arka yan blokları)
    for side, tag in ((-1.0, "L"), (1.0, "R")):
        pod_bm = make_beveled_box_bm((0.18, 0.64, 0.34), center=(side * 0.54, -0.44, 0.06), bevel=0.025)
        link_mesh_object(f"Hull_SidePod_{tag}", pod_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)

    # Üst çatı omurgası
    spine_bm = make_beveled_box_bm((0.46, 0.86, 0.10), center=(0.0, -0.26, 0.48), bevel=0.02)
    link_mesh_object("Hull_Roof_Spine", spine_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)


def build_02_biocargo(mats, col, root):
    """02_BioCargo: Üstten seçilen 3 soğutmalı camgöbeği numune kapsülü + koruyucu çerçeve (L ~ 1.96m)."""
    build_shared_chassis("BioCargo", mats, col, root, body_len=1.60, body_width=1.14)

    # Ön ve arka kırık beyaz uç koruma kemerleri
    for y_pos, tag in ((0.66, "Front"), (-0.66, "Rear")):
        bulk_bm = make_beveled_box_bm((1.12, 0.24, 0.54), center=(0.0, y_pos, 0.16), bevel=0.035, taper_top_xy=(0.90, 0.90))
        link_mesh_object(f"BioCargo_Bulkhead_{tag}", bulk_bm, mats["Mat_Hull_OffWhite"], col, parent=root)

    # Yan koruma rayları
    for side, tag in ((-1.0, "L"), (1.0, "R")):
        rail_bm = make_beveled_box_bm((0.10, 1.12, 0.14), center=(side * 0.52, 0.0, 0.28), bevel=0.02)
        link_mesh_object(f"BioCargo_SideRail_{tag}", rail_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)

    # 3 adet üstten net okunan soğutmalı biyo-kapsül (Y boyunca dizili, X boyunca yatay)
    for idx, y_pos in enumerate((-0.36, 0.0, 0.36), start=1):
        tube_bm = make_cylinder_bm(radius=0.145, length=0.92, axis="X", center=(0.0, y_pos, 0.20), segments=16, bevel_caps=0.02)
        link_mesh_object(f"BioCargo_Tube_{idx:02d}", tube_bm, mats["Mat_BioCryo_Cyan"], col, parent=root, smooth=True)

        # Kapsül uç kelepçeleri
        for side, tag in ((-1.0, "L"), (1.0, "R")):
            cap_bm = make_cylinder_bm(radius=0.165, length=0.10, axis="X", center=(side * 0.42, y_pos, 0.20), segments=16, bevel_caps=0.01)
            link_mesh_object(f"BioCargo_Clamp_{idx:02d}_{tag}", cap_bm, mats["Mat_Chassis_DarkSlate"], col, parent=root, smooth=True)


def build_03_passenger(mats, col, root):
    """03_Passenger: Uzun koyu pencere şeridi girintisi ve sıcak iç ışık yüzeyi (L ~ 1.96m)."""
    build_shared_chassis("Passenger", mats, col, root, body_len=1.60, body_width=1.14)

    # Alt kabin gövdesi
    lower_bm = make_beveled_box_bm((1.12, 1.54, 0.24), center=(0.0, 0.0, 0.02), bevel=0.03)
    link_mesh_object("Passenger_LowerHull", lower_bm, mats["Mat_Hull_OffWhite"], col, parent=root)

    # Ön ve arka kalın kırık beyaz kabin başlıkları
    for y_pos, tag in ((0.64, "Front"), (-0.64, "Rear")):
        end_bm = make_beveled_box_bm((1.10, 0.28, 0.44), center=(0.0, y_pos, 0.28), bevel=0.035, taper_top_xy=(0.88, 0.90))
        link_mesh_object(f"Passenger_EndCap_{tag}", end_bm, mats["Mat_Hull_OffWhite"], col, parent=root)

    # Orta pencere şeridi koyu çerçeve girintisi
    frame_bm = make_beveled_box_bm((1.02, 1.06, 0.24), center=(0.0, 0.0, 0.26), bevel=0.015)
    link_mesh_object("Passenger_WindowRecess", frame_bm, mats["Mat_Chassis_DarkSlate"], col, parent=root)

    # Sol ve sağ sıcak iç ışık pencere bantları (Mat_Passenger_WarmWindow)
    for side, tag in ((-1.0, "L"), (1.0, "R")):
        win_bm = make_beveled_box_bm((0.04, 0.96, 0.15), center=(side * 0.51, 0.0, 0.26), bevel=0.008)
        link_mesh_object(f"Passenger_WindowGlow_{tag}", win_bm, mats["Mat_Passenger_WarmWindow"], col, parent=root)

    # Yuvarlatılmış/pahlı üst tavan kabini
    roof_bm = make_beveled_box_bm((1.00, 1.38, 0.16), center=(0.0, 0.0, 0.46), bevel=0.04, taper_top_xy=(0.78, 0.92))
    link_mesh_object("Passenger_Roof", roof_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)


def build_04_freight(mats, col, root):
    """04_Freight: Düz platform üstüne kemerlenmiş ağır sandık/tüp yük bloğu + muted turuncu aksan (L ~ 1.96m)."""
    build_shared_chassis("Freight", mats, col, root, body_len=1.60, body_width=1.18)

    # Düz yük platformu güvertesi
    deck_bm = make_beveled_box_bm((1.18, 1.56, 0.14), center=(0.0, 0.0, -0.02), bevel=0.02)
    link_mesh_object("Freight_FlatbedDeck", deck_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)

    # İki ağır endüstriyel konteyner/sandık bloğu (ön/arka)
    for idx, y_pos in enumerate((-0.34, 0.34), start=1):
        crate_bm = make_beveled_box_bm((1.04, 0.60, 0.48), center=(0.0, y_pos, 0.30), bevel=0.03)
        link_mesh_object(f"Freight_Container_{idx:02d}", crate_bm, mats["Mat_Hull_OffWhite"], col, parent=root)

        # Muted endüstriyel turuncu kimlik bandı (sarı DEĞİL)
        stripe_bm = make_beveled_box_bm((1.08, 0.22, 0.22), center=(0.0, y_pos, 0.34), bevel=0.015)
        link_mesh_object(f"Freight_AccentBand_{idx:02d}", stripe_bm, mats["Mat_Freight_MutedOrange"], col, parent=root)

    # Ağır koyu çelik sabitleme kemerleri (3 adet)
    for idx, y_pos in enumerate((-0.52, 0.0, 0.52), start=1):
        strap_bm = make_beveled_box_bm((1.12, 0.07, 0.54), center=(0.0, y_pos, 0.30), bevel=0.01)
        link_mesh_object(f"Freight_TieStrap_{idx:02d}", strap_bm, mats["Mat_Chassis_DarkSlate"], col, parent=root)


def build_05_turret(mats, col, root):
    """
    05_Turret: Alçak koyu platform + ayrı dönebilecek Turret_Head çocuk objesi.
    Turret_Head pivotu tam taret yaw dönüş merkezindedir (Blender (0, 0, 0.22) -> Unity (0, 0.22, 0)).
    """
    build_shared_chassis("Turret", mats, col, root, body_len=1.60, body_width=1.16)

    # Alçak zırhlı taret platformu
    base_bm = make_beveled_box_bm((1.12, 1.48, 0.22), center=(0.0, 0.0, 0.02), bevel=0.03, taper_top_xy=(0.90, 0.92))
    link_mesh_object("Turret_Platform", base_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)

    # Döner taret halkası (kaide)
    ring_bm = make_cylinder_bm(radius=0.40, length=0.12, axis="Z", center=(0.0, 0.0, 0.16), segments=20, bevel_caps=0.015)
    link_mesh_object("Turret_RingBase", ring_bm, mats["Mat_Chassis_DarkSlate"], col, parent=root, smooth=True)

    # Ayrı dönebilen çocuk obje: Turret_Head (pivot tam yaw merkezinde!)
    turret_pivot = Vector((0.0, 0.0, 0.22))
    head_bm = make_beveled_box_bm((0.62, 0.72, 0.30), center=(0.0, -0.04, 0.15), bevel=0.035, taper_top_xy=(0.82, 0.84))
    turret_head = link_mesh_object("Turret_Head", head_bm, mats["Mat_Turret_DarkAccent"], col, parent=root, location=turret_pivot)

    # Turret_Head'e bağlı çift namlu (+Y ileri yönünde)
    for side, tag in ((-1.0, "L"), (1.0, "R")):
        barrel_bm = make_cylinder_bm(radius=0.048, length=0.66, axis="Y", center=(side * 0.14, 0.44, 0.16), segments=12, bevel_caps=0.008)
        link_mesh_object(f"Turret_Barrel_{tag}", barrel_bm, mats["Mat_Chassis_DarkSlate"], col, parent=turret_head, smooth=True)

    # Hedefleme sensörü muted turuncu aksanı
    sensor_bm = make_beveled_box_bm((0.18, 0.22, 0.10), center=(0.0, 0.08, 0.32), bevel=0.015)
    link_mesh_object("Turret_OpticsAccent", sensor_bm, mats["Mat_Freight_MutedOrange"], col, parent=turret_head)


def build_06_fuelcryo(mats, col, root):
    """06_FuelCryo: Yanlardan hafif taşan basınçlı tank blokları ve boru yer tutucuları (L ~ 1.96m, W ~ 1.28m)."""
    build_shared_chassis("FuelCryo", mats, col, root, body_len=1.60, body_width=1.10)

    # Orta omurga bloğu
    spine_bm = make_beveled_box_bm((0.52, 1.48, 0.40), center=(0.0, 0.0, 0.12), bevel=0.03)
    link_mesh_object("FuelCryo_CoreSpine", spine_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)

    # Yanlardan hafif taşan (X = +-0.44m, r = 0.20m -> toplam W = 1.28m) yatay basınçlı kriyo tankları
    for side, tag in ((-1.0, "L"), (1.0, "R")):
        tank_bm = make_cylinder_bm(radius=0.20, length=1.36, axis="Y", center=(side * 0.44, 0.0, 0.16), segments=18, bevel_caps=0.035)
        link_mesh_object(f"FuelCryo_Tank_{tag}", tank_bm, mats["Mat_Hull_OffWhite"], col, parent=root, smooth=True)

        # Camgöbeği kriyo halka göstergeleri (ön/arka)
        for idx, y_pos in enumerate((-0.34, 0.34), start=1):
            ring_bm = make_cylinder_bm(radius=0.212, length=0.12, axis="Y", center=(side * 0.44, y_pos, 0.16), segments=18, bevel_caps=0.01)
            link_mesh_object(f"FuelCryo_CyanBand_{tag}_{idx:02d}", ring_bm, mats["Mat_BioCryo_Cyan"], col, parent=root, smooth=True)

    # Üst soğutma borusu yer tutucuları
    for side, tag in ((-1.0, "L"), (1.0, "R")):
        pipe_bm = make_cylinder_bm(radius=0.045, length=1.32, axis="Y", center=(side * 0.14, 0.0, 0.38), segments=12, bevel_caps=0.008)
        link_mesh_object(f"FuelCryo_TopPipe_{tag}", pipe_bm, mats["Mat_BioCryo_Cyan"], col, parent=root, smooth=True)


def build_07_thruster(mats, col, root):
    """07_Thruster: Arka yarıdan dışa taşan koyu çelik itici blokları ve egzoz nozulu yüzeyi (L ~ 2.00m, W ~ 1.28m)."""
    build_shared_chassis("Thruster", mats, col, root, body_len=1.60, body_width=1.10)

    # Ön gövde reaktör/yakıt besleme bloğu
    front_bm = make_beveled_box_bm((1.00, 0.84, 0.46), center=(0.0, 0.34, 0.14), bevel=0.035, taper_top_xy=(0.88, 0.92))
    link_mesh_object("Thruster_CoreBody", front_bm, mats["Mat_Hull_OffWhite"], col, parent=root)

    # Arka yarıdan dışa taşan çift ağır koyu çelik itici podu (W ~ 1.28m)
    for side, tag in ((-1.0, "L"), (1.0, "R")):
        pod_bm = make_beveled_box_bm((0.36, 0.92, 0.44), center=(side * 0.46, -0.26, 0.14), bevel=0.03)
        link_mesh_object(f"Thruster_Nacelle_{tag}", pod_bm, mats["Mat_Chassis_DarkSlate"], col, parent=root)

        # Isı kalkanı yan plakası
        shield_bm = make_beveled_box_bm((0.06, 0.72, 0.28), center=(side * 0.64, -0.24, 0.14), bevel=0.015)
        link_mesh_object(f"Thruster_HeatShield_{tag}", shield_bm, mats["Mat_Panel_WarmGrey"], col, parent=root)

        # Arkaya (-Y) bakan egzoz çanı
        bell_bm = make_cylinder_bm(radius=0.16, length=0.22, axis="Y", center=(side * 0.46, -0.78, 0.14), segments=16, bevel_caps=0.015)
        link_mesh_object(f"Thruster_NozzleBell_{tag}", bell_bm, mats["Mat_Turret_DarkAccent"], col, parent=root, smooth=True)

        # Parlak buz-mavi egzoz nozulu iç yüzeyi
        glow_bm = make_cylinder_bm(radius=0.125, length=0.06, axis="Y", center=(side * 0.46, -0.88, 0.14), segments=16, bevel_caps=0.005)
        link_mesh_object(f"Thruster_ExhaustCore_{tag}", glow_bm, mats["Mat_Thruster_Exhaust"], col, parent=root, smooth=True)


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
def build_all_wagons():
    if CLEAR_EXISTING_SCENE:
        clear_scene()

    mats = ensure_materials()
    builders = [
        ("01_Hull",      "Module_Hull_Root",      "SM_Wagon_Hull.fbx",      build_01_hull),
        ("02_BioCargo",  "Module_BioCargo_Root",  "SM_Wagon_BioCargo.fbx",  build_02_biocargo),
        ("03_Passenger", "Module_Passenger_Root", "SM_Wagon_Passenger.fbx", build_03_passenger),
        ("04_Freight",   "Module_Freight_Root",   "SM_Wagon_Freight.fbx",   build_04_freight),
        ("05_Turret",    "Module_Turret_Root",    "SM_Wagon_Turret.fbx",    build_05_turret),
        ("06_FuelCryo",  "Module_FuelCryo_Root",  "SM_Wagon_FuelCryo.fbx",  build_06_fuelcryo),
        ("07_Thruster",  "Module_Thruster_Root",  "SM_Wagon_Thruster.fbx",  build_07_thruster),
    ]

    created = []
    for index, (col_name, root_name, fbx_name, fn) in enumerate(builders):
        col = get_or_create_collection(col_name)
        x_offset = (index - 3) * PREVIEW_SPACING_X if ARRANGE_PREVIEW_ROW else 0.0
        root = create_root_empty(root_name, col, location=(x_offset, 0.0, 0.0))
        fn(mats, col, root)
        created.append((col, root, fbx_name))

    if EXPORT_FBX:
        for col, root, fbx_name in created:
            export_collection_fbx(col, root, fbx_name)

    print("[LastLifeline] 7 vagon blockout koleksiyonu oluşturuldu. (İleri: Blender +Y -> Unity +Z)")


if __name__ == "__main__":
    build_all_wagons()
