// Import settings for the Blender building kit (Tools/Blender/city_kit.py → Resources/ModelCity/Kit/kit_<name>.fbx):
// readable meshes (ModelCity combines them at start), no animation, cameras, lights or colliders. Submesh materials
// keep their Blender names (shell, home, glass, ...); ModelCity swaps in its own materials by those names.
using UnityEditor;

namespace Sector.ModelCity.EditorTools
{
    public class KitImporter : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("ModelCity/Kit/")) return;
            var m = (ModelImporter)assetImporter;
            m.isReadable = true;
            m.importAnimation = false;
            m.animationType = ModelImporterAnimationType.None;
            m.importCameras = false;
            m.importLights = false;
            m.addCollider = false;
            m.importBlendShapes = false;
            m.importNormals = ModelImporterNormals.Import;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            m.meshCompression = ModelImporterMeshCompression.Off;
        }
    }
}
