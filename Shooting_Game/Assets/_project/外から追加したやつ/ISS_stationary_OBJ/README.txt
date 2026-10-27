ISS stationary OBJ conversion

Files:
- ISS_stationary.obj : model geometry
- ISS_stationary.mtl : OBJ material definitions
- *.png              : extracted base-color textures

Keep the OBJ, MTL, and PNG files in the same folder when importing.
The source GLB uses PBR metallic/roughness materials. OBJ/MTL cannot reproduce all PBR properties exactly, so metallic, roughness, normal-map, and node hierarchy behavior may differ from the GLB.
Coordinate transforms from the GLB scene have been baked into the exported OBJ geometry.
