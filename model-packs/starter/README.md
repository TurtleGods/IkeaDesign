# Starter furniture model pack

This pack starts with a manually constructed **visual approximation** of the
[MICKE white desk, product 803.542.76](https://www.ikea.com.tw/zh/products/home-workspace/home-desks/micke-art-80354276).
The published product dimensions are 105 × 50 × 75 cm. Geometry such as panel
thicknesses, internal construction, and the cable opening is inferred. The
model is for room layout and visualization, not manufacturing or assembly.

Open Homeform Studio, choose **匯入 GLB 模型**, and select the file in `models/`.
Use **儲存至我的模型庫** in Homeform to reuse it in later projects. The catalog
JSON is a simple index for future pack tooling; Homeform currently imports the
GLB file directly rather than installing an entire pack at once.
`Homeform-Starter-Model-Pack.zip` contains this folder for easy download and
transfer. Extract it before importing the GLB.

To rebuild all models in this pack after editing a definition in `source/`:

```powershell
python tools/build_model_pack.py
```

This pack contains independently authored geometry and materials. It contains
no IKEA image, logo, or original 3D asset, and is not affiliated with IKEA.
The product name and number identify the reference item. Rights and licensing
for redistribution of this model pack have not yet been selected.
