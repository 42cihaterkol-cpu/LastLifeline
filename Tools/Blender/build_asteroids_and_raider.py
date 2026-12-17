"""
Last Lifeline — Asteroid Varyantları & Korsan Baskın Gemisi Blockout (Blender 5.1+)
===================================================================================

Eksen ve Ölçek Sözleşmesi (Unity <-> Blender):
- Asteroid Varyantları (Asteroid_Var01 .. Asteroid_Var06):
  - Deterministik seed ile üretilen 6 düşük poligonlu köşeli (faceted) kaya varyantı.
  - Yatay yarıçap ~0.70m (X/Y çapı ~1.40m), dikeyde hafif basık ~0.60m (Z çapı ~1.20m).
  - Origin tam kütle/sınır merkezinde (0, 0, 0). Mevcut Asteroid_Base (1.4, 1.2, 1.4) ölçeği ve
    ShowerAsteroid SizeScale [0.55 .. 1.45] ile doğrudan uyumludur.
- Korsan Baskın Gemisi (Raider_Blockout — Sprint 6):
  - Blender İleri (Burun) = +Y -> FBX Export (axis_forward='-Z', axis_up='Y', bake_space_transform=True)
    -> Unity Lokal İleri (Mavi Ok) = +Z.
  - Tek parça yüksek kontrastlı kaba blok (L ~ 2.10m, W ~ 1.56m, H ~ 0.64m, origin = (0, 0, 0)).
  - Materyal slotları: Mat_Chassis_DarkSlate + Mat_Freight_MutedOrange + Mat_Thruster_Exhaust.
  - SARI YASAĞI: Mat_State_Malfunctioning kullanılmaz.
"""

import math
import os
import random
import bpy
import bmesh
from mathutils import Matrix, Vector

# ---------------------------------------------------------------------------
# Kullanıcı Ayarları
# ---------------------------------------------------------------------------
CLEAR_EXISTING_SCENE = True
ARRANGE_PREVIEW_LAYOUT = True  # Viewport'ta varyantları yan yana dizer; FBX export'ta her biri (0,0,0) olur.
EXPORT_FBX = False             # True yapıldığında her varlık ayrı FBX olarak EXPORT_DIR altına yazılır.

ASTEROID_SEEDS = (104729, 224737, 350377, 479909, 611953, 746773)
ASTEROID_RADIUS_XY = 0.70      # Yatay yarıçap (~1.4m çap)
ASTEROID_RADIUS_Z = 0.60       # Dikey yarıçap (~1.2m yükseklik, hafif basık)

_SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
EXPORT_DIR = os.path.normpath(os.path.join(_SCRIPT_DIR, "..", "..", "Assets", "_Project", "Models", "Threats"))


# ---------------------------------------------------------------------------
# Ortak Materyal Paleti
# ---------------------------------------------------------------------------
PALETTE_SPEC = {
    "Mat_Chassis_DarkSlate":   ((0.169, 0.196, 0.235, 1.0), 0.45, 0.52, None, 0.0),
    "Mat_Panel_WarmGrey":      ((0.682, 0.698, 0.714, 1.0), 0.15, 0.72, None, 0.0),
    "Mat_Freight_MutedOrange": ((0.788, 0.416, 0.169, 1.0), 0.20, 0.55, None, 0.0),
    "Mat_Turret_DarkAccent":   ((0.208, 0.239, 0.282, 1.0), 0.50, 0.45, None, 0.0),
    "Mat_Thruster_Exhaust":    ((0.361, 0.882, 1.000, 1.0), 0.05, 0.20, (0.361, 0.882, 1.000, 1.0), 2.4),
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
# Sahne Yardımcıları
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


# ---------------------------------------------------------------------------
# 6 Varyantlı Deterministik Düşük Poligonlu Asteroid Üretici
# ---------------------------------------------------------------------------
def build_asteroid_variant(name, seed, mats, col, location=(0.0, 0.0, 0.0)):
    rng = random.Random(seed)

    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)

    # Deterministik kaya düzlemi itmeleri (köşeli kırık kaya silüeti)
    lobe_dirs = []
    for _ in range(5):
        v = Vector((rng.uniform(-1.0, 1.0), rng.uniform(-1.0, 1.0), rng.uniform(-0.8, 0.8)))
        if v.length < 1e-4:
            v = Vector((1.0, 0.0, 0.0))
        v.normalize()
        lobe_dirs.append((v, rng.uniform(-0.22, 0.24)))

    # Hafif eksen asimetrisi
    axis_stretch = Vector((
        rng.uniform(0.86, 1.14),
        rng.uniform(0.86, 1.14),
        rng.uniform(0.84, 1.06),
    ))

    for vert in bm.verts:
        n = vert.co.normalized()
        disp = 1.0 + rng.uniform(-0.14, 0.14)
        for d, strength in lobe_dirs:
            dot = n.dot(d)
            if dot > 0.25:
                disp += (dot - 0.25) * strength
        vert.co = Vector((
            n.x * disp * axis_stretch.x,
            n.y * disp * axis_stretch.y,
            n.z * disp * axis_stretch.z,
        ))

    # Origin'i tam kütle/köşe ortalamasına çek
    centroid = Vector((0.0, 0.0, 0.0))
    for vert in bm.verts:
        centroid += vert.co
    centroid /= max(1, len(bm.verts))
    for vert in bm.verts:
        vert.co -= centroid

    # Hedef yarıçaplara normalize et (yatay ~0.70m, dikey ~0.60m)
    max_xy = max(math.hypot(v.co.x, v.co.y) for v in bm.verts)
    max_z = max(abs(v.co.z) for v in bm.verts)
    scale_xy = ASTEROID_RADIUS_XY / max(1e-4, max_xy)
    scale_z = ASTEROID_RADIUS_Z / max(1e-4, max_z)

    for vert in bm.verts:
        vert.co.x *= scale_xy
        vert.co.y *= scale_xy
        vert.co.z *= scale_z

    # Keskin köşeli okunabilirlik için düz gölgeleme (flat shading)
    for face in bm.faces:
        face.smooth = False
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(location)
    obj.data.materials.append(mats["Mat_Chassis_DarkSlate"])
    col.objects.link(obj)
    return obj


# ---------------------------------------------------------------------------
# Korsan Baskın Gemisi (Raider_Blockout — Tek Parça Çok Materyalli Mesh)
# ---------------------------------------------------------------------------
def _append_box_to_bm(target_bm, size_xyz, center, mat_index, bevel=0.025, nose_taper_x=None, sweep_y=0.0):
    sub = bmesh.new()
    bmesh.ops.create_cube(sub, size=1.0)
    sx, sy, sz = size_xyz
    bmesh.ops.scale(sub, vec=(sx, sy, sz), verts=sub.verts)

    if nose_taper_x is not None:
        for v in sub.verts:
            if v.co.y > 0.0:
                v.co.x *= nose_taper_x
                v.co.z *= 0.65

    if sweep_y != 0.0:
        for v in sub.verts:
            if abs(v.co.x) > sx * 0.25:
                v.co.y += sweep_y

    if bevel > 0.0:
        bmesh.ops.bevel(
            sub,
            geom=list(sub.edges),
            offset=min(bevel, min(sx, sy, sz) * 0.28),
            segments=1,
            affect="EDGES",
            clamp_overlap=True,
        )

    bmesh.ops.translate(sub, vec=Vector(center), verts=sub.verts)
    for face in sub.faces:
        face.material_index = mat_index
        face.smooth = False

    tmp = bpy.data.meshes.new("_tmp_raider_part")
    sub.to_mesh(tmp)
    sub.free()

    prev_face_count = len(target_bm.faces)
    target_bm.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)

    target_bm.faces.ensure_lookup_table()
    for i in range(prev_face_count, len(target_bm.faces)):
        target_bm.faces[i].material_index = mat_index
        target_bm.faces[i].smooth = False


def build_raider_blockout(mats, col, location=(0.0, 0.0, 0.0)):
    """
    Sprint 6 korsan baskın gemisi (tek parça mesh, burun +Y -> Unity +Z).
    Ölçüler: Boy ~ 2.12m (Y: -1.00 .. +1.12), Genişlik ~ 1.56m, Yükseklik ~ 0.62m.
    Materyal slotları:
      0: Mat_Chassis_DarkSlate   (ana gövde & kanatlar)
      1: Mat_Freight_MutedOrange (agresif burun/kanat aksanları)
      2: Mat_Thruster_Exhaust    (çift arka egzoz nozulu)
    """
    bm = bmesh.new()

    # Ana sivrilen avcı gövdesi (+Y burun)
    _append_box_to_bm(bm, (0.64, 1.92, 0.42), center=(0.0, 0.08, 0.0), mat_index=0, bevel=0.04, nose_taper_x=0.35)

    # Üst kokpit sırtı
    _append_box_to_bm(bm, (0.36, 0.74, 0.22), center=(0.0, -0.05, 0.24), mat_index=0, bevel=0.03, nose_taper_x=0.65)

    # Geriye süpürülmüş keskin yan kanatlar (W = 1.56m)
    for side in (-1.0, 1.0):
        _append_box_to_bm(
            bm,
            (0.56, 0.86, 0.16),
            center=(side * 0.50, -0.20, -0.02),
            mat_index=0,
            bevel=0.025,
            sweep_y=-0.22,
        )
        # Kanat üzeri yüksek kontrastlı muted turuncu korsan şeridi
        _append_box_to_bm(
            bm,
            (0.28, 0.46, 0.18),
            center=(side * 0.48, -0.14, 0.0),
            mat_index=1,
            bevel=0.015,
            sweep_y=-0.10,
        )
        # Ön ikiz silah podu
        _append_box_to_bm(
            bm,
            (0.10, 0.58, 0.10),
            center=(side * 0.36, 0.56, -0.06),
            mat_index=0,
            bevel=0.015,
        )
        # Arka itici egzoz yüzeyi
        _append_box_to_bm(
            bm,
            (0.18, 0.14, 0.18),
            center=(side * 0.20, -0.94, 0.0),
            mat_index=2,
            bevel=0.015,
        )

    # Burun üstü muted turuncu kimlik plakası
    _append_box_to_bm(bm, (0.22, 0.42, 0.08), center=(0.0, 0.58, 0.18), mat_index=1, bevel=0.012, nose_taper_x=0.6)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new("Raider_Blockout_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Raider_Blockout", mesh)
    obj.location = Vector(location)
    obj.data.materials.append(mats["Mat_Chassis_DarkSlate"])
    obj.data.materials.append(mats["Mat_Freight_MutedOrange"])
    obj.data.materials.append(mats["Mat_Thruster_Exhaust"])
    col.objects.link(obj)
    return obj


# ---------------------------------------------------------------------------
# Opsiyonel Güvenli FBX Dışa Aktarım (Blender 5.1 Uyumlu)
# ---------------------------------------------------------------------------
def safe_export_fbx(filepath, **kwargs):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    valid_props = set(bpy.ops.export_scene.fbx.get_rna_type().properties.keys())
    filtered = {k: v for k, v in kwargs.items() if k in valid_props}
    bpy.ops.export_scene.fbx(filepath=filepath, **filtered)


def export_single_object_fbx(obj, filename):
    saved_loc = obj.location.copy()
    obj.location = Vector((0.0, 0.0, 0.0))
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    out_path = os.path.join(EXPORT_DIR, filename)
    safe_export_fbx(
        out_path,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_space_transform=True,
        bake_space_transform=True,
        object_types={"MESH"},
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
    )

    obj.location = saved_loc
    bpy.context.view_layer.update()
    print(f"[LastLifeline] Exported FBX -> {out_path}")


# ---------------------------------------------------------------------------
# Ana Giriş Noktası
# ---------------------------------------------------------------------------
def build_all_threats():
    if CLEAR_EXISTING_SCENE:
        clear_scene()

    mats = ensure_materials()

    col_ast = get_or_create_collection("01_Asteroids")
    asteroids = []
    for idx, seed in enumerate(ASTEROID_SEEDS, start=1):
        x_pos = (idx - 3.5) * 2.1 if ARRANGE_PREVIEW_LAYOUT else 0.0
        name = f"Asteroid_Var{idx:02d}"
        obj = build_asteroid_variant(name, seed, mats, col_ast, location=(x_pos, 0.0, 0.0))
        asteroids.append((obj, f"SM_{name}.fbx"))

    col_raider = get_or_create_collection("02_Raider")
    raider_loc = (0.0, 3.2, 0.0) if ARRANGE_PREVIEW_LAYOUT else (0.0, 0.0, 0.0)
    raider = build_raider_blockout(mats, col_raider, location=raider_loc)

    if EXPORT_FBX:
        for obj, fbx_name in asteroids:
            export_single_object_fbx(obj, fbx_name)
        export_single_object_fbx(raider, "SM_Raider_Blockout.fbx")

    print("[LastLifeline] 6 asteroid varyantı ve Raider_Blockout oluşturuldu.")


if __name__ == "__main__":
    build_all_threats()
