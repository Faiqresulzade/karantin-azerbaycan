import json,os,sys,urllib.request
from concurrent.futures import ThreadPoolExecutor
UA={'User-Agent':'KarantinAzerbaycan-dev/1.0'}
def J(u): return json.loads(urllib.request.urlopen(urllib.request.Request(u,headers=UA),timeout=60).read())
def dl(u,p):
    if os.path.exists(p) and os.path.getsize(p)>0: return
    os.makedirs(os.path.dirname(p),exist_ok=True); b=urllib.request.urlopen(urllib.request.Request(u,headers=UA),timeout=180).read(); open(p,'wb').write(b)
TEX={n:'2k' for n in 'white_sandstone_blocks_02 medieval_blocks_05 sandstone_blocks_08 rough_plaster_broken worn_mossy_plasterwall white_rough_plaster cobblestone_floor_08 rock_tile_floor rocky_trail grey_plaster_02'.split()}
TEX.update({n:'1k' for n in 'burned_ground_01 roof_09 worn_corrugated_iron weathered_planks brown_planks_05 rusty_metal_04 bitumen'.split()})
# 28 May: asfalt, metro mərməri, perron, qatar
TEX.update({n:'1k' for n in 'asphalt_02 pavement_03 concrete_pavement marble_01 granite_tile_03 granite_tile long_white_tiles floor_tiles_06 concrete_floor_worn_001 damaged_concrete_floor gravel_stones green_metal_rust painted_metal_shutter worn_shutter concrete_wall_006 stone_tile_wall painted_concrete'.split()})
MOD='flood_lights portable_searchlight metal_detector vintage_suitcase wheelchair_01 security_camera_01 fire_hydrant mounted_fluorescent_lights steel_frame_shelves_01 television_02 WetFloorSign_01 hand_truck planter_box_02 CashRegister_01 water_manhole_cover fire_alarm korean_fire_extinguisher_01 modular_chainlink_fence metal_office_desk medical_box wall_clock propane_tank portable_generator painted_wooden_bench plastic_monobloc_chair_01 industrial_caged_sconce shrub_03 pachira_aquatica_01 ceiling_fan modular_fort_01 modular_fire_escape modular_electric_cables modular_pipes modular_metal_gutter rollershutter_door rollershutter_window_02 rollershutter_window_03 large_castle_door large_iron_gate exterior_aircon_unit covered_car trashbag metal_trash_can utility_box_01 utility_box_02 power_box_01 street_lamp_01 street_lamp_02 industrial_wall_lamp wooden_crate_01 old_military_crate cardboard_box_01 plastic_crate_01 Barrel_01 barrel_03 wooden_barrels_01 concrete_road_barrier concrete_road_barrier_02 old_tyre rusted_wheel_rim_01 can_rusted cement_bag planter_box_01 planter_pot_clay potted_plant_01 namaqualand_boulders_01 rock_moss_set_01 namaqualand_stones_01 painted_wooden_bench plastic_monobloc_chair_01 wooden_table_02 WoodenTable_01 worn_metal_rack wooden_bookshelf_worn wooden_display_shelves_01 old_bed_frame television_02 tea_set_01 brass_pot_01 lion_head wooden_ladder water_manhole_cover small_lpg_tank metal_jerrycan wooden_lantern_01 caged_hanging_light nettle_plant dead_quiver_trunk vintage_suitcase ceramic_pot'.split()
jobs=[]
def tex(n):
    f=J('https://api.polyhaven.com/files/'+n); r=TEX[n]
    for k in ('Diffuse','nor_gl','Rough','AO','Displacement'):
        if k in f and r in f[k]: 
            q=f[k][r]; e='jpg' if 'jpg' in q else 'png'; dl(q[e]['url'],f'tex/{n}/{k}.{e}')
        else: print(n,'yox',k)
def mod(n):
    f=J('https://api.polyhaven.com/files/'+n)['gltf']['1k']['gltf']; b=f'mod/{n}/'
    dl(f['url'],b+n+'.gltf')
    for k,v in f['include'].items(): dl(v['url'],b+k)
def run(a):
    fn,n=a
    for t in range(3):
        try: fn(n); return
        except Exception as e: err=e
    print('XƏTA',n,err)
with ThreadPoolExecutor(8) as ex: list(ex.map(run,[(tex,n) for n in TEX]+[(mod,n) for n in MOD]))
