using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PressurePump.Hub
{
    [CustomEditor(typeof(MainHubCharacterCatalog))]
    public sealed class MainHubCharacterCatalogEditor : Editor
    {
        [Serializable] private sealed class ServerCatalog
        {
            public string[] characterIds;
            public ServerProduct[] products;
        }

        [Serializable] private sealed class ServerProduct
        {
            public string id, name, description;
            public int price;
        }

        private static bool generating;
        private static MainHubCharacterCatalog queued;
        private string publishError;
        private bool showCharacters = true, showProducts = true;
        private static string PathKey => Application.dataPath + "/PressurePump/MainHubCatalog";

        private void OnEnable()
        {
            // OnEnable của asset đã chuyển dữ liệu cũ trong bộ nhớ, lưu lại khi mở Inspector.
            var catalog = (MainHubCharacterCatalog)target;
            catalog.Upgrade();
            EditorUtility.SetDirty(catalog);
        }

        public override void OnInspectorGUI()
        {
            var catalog = (MainHubCharacterCatalog)target;
            using var editing = new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode);
            int characterCount = Mathf.Max(1, EditorGUILayout.DelayedIntField("Số mẫu nhân vật", catalog.Characters.Count));
            int productCount = Mathf.Max(0, EditorGUILayout.DelayedIntField("Số vật phẩm bán", catalog.Products.Count));
            bool resized = characterCount != catalog.Characters.Count || productCount != catalog.Products.Count;
            if (resized)
            {
                Undo.RecordObject(catalog, "Đổi số mục MainHub");
                catalog.ResizeCharacters(characterCount);
                catalog.ResizeProducts(productCount);
                EditorUtility.SetDirty(catalog);
            }

            serializedObject.Update();
            DrawRows("characters", "Mẫu nhân vật", "Mẫu", ref showCharacters, true);
            DrawRows("products", "Vật phẩm cửa hàng", "Vật phẩm", ref showProducts, false);
            bool changed = serializedObject.ApplyModifiedProperties() || resized;
            if (GUILayout.Button("Gán nhanh 4 mẫu từ thư mục Players"))
                changed |= FillKnownModels(catalog);

            EditorGUILayout.Space();
            string path = EditorPrefs.GetString(PathKey);
            EditorGUILayout.HelpBox(string.IsNullOrEmpty(path)
                ? "Chọn file MainHubCatalog.json trong thư mục Server một lần để tự xuất mỗi khi sửa danh mục."
                : $"Tự xuất danh mục đến {path}", MessageType.Info);

            if (GUILayout.Button("Chọn file danh mục của AuthServer"))
            {
                string folder = string.IsNullOrEmpty(path) ? "" : Path.GetDirectoryName(path);
                string selected = EditorUtility.SaveFilePanel("File danh mục máy chủ", folder, "MainHubCatalog", "json");
                if (!string.IsNullOrEmpty(selected))
                {
                    EditorPrefs.SetString(PathKey, selected);
                    path = selected;
                    changed = true;
                }
            }

            if (changed || GUILayout.Button("Xuất danh mục ngay"))
            {
                publishError = Validate(catalog);
                if (publishError == null && !string.IsNullOrEmpty(path))
                    publishError = Publish(catalog, path);
                if (changed) ScheduleThumbnails(catalog);
            }

            if (publishError != null) EditorGUILayout.HelpBox(publishError, MessageType.Error);
            if (GUILayout.Button("Tạo ảnh cho các mẫu đã gán prefab"))
                ScheduleThumbnails(catalog);

            if (!generating && queued == null)
                ScheduleThumbnails(catalog, onlyIfNeeded: true);
        }

        private static bool FillKnownModels(MainHubCharacterCatalog catalog)
        {
            const string folder = "Assets/Characters/Players";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                Debug.LogWarning($"Chưa tìm thấy {folder}.", catalog);
                return false;
            }

            string[] names = { "factory-worker-f_uwa72q", "camper-f_wlt8at", "count_mfngbx", "luthier_oz06fk" };
            string[] labels = { "Công nhân nhà máy", "Camper", "Count", "Luthier" };
            bool changed = false;
            for (int i = 0; i < Math.Min(names.Length, catalog.Characters.Count); i++)
            {
                var model = catalog.Characters[i];
                if (model == null || model.prefab != null) continue;
                string directory = folder + "/" + names[i];
                string asset = AssetDatabase.IsValidFolder(directory) ? directory + "/" + names[i] : null;
                var prefab = asset == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(asset + ".prefab");
                if (prefab == null && asset != null)
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(asset + ".fbx");

                if (prefab == null)
                {
                    Debug.LogWarning($"Chưa thấy Prefab hoặc FBX tên {names[i]}. Bạn vẫn có thể kéo file vào ô mẫu.", catalog);
                    continue;
                }

                if (!changed) Undo.RecordObject(catalog, "Gán mẫu từ thư mục Players");
                model.prefab = prefab;
                if (string.IsNullOrWhiteSpace(model.displayName)) model.displayName = labels[i];
                changed = true;
            }

            if (changed) EditorUtility.SetDirty(catalog);
            return changed;
        }

        private void DrawRows(string field, string heading, string label, ref bool expanded, bool characters)
        {
            expanded = EditorGUILayout.Foldout(expanded, heading, true);
            if (!expanded) return;
            var array = serializedObject.FindProperty(field);
            for (int i = 0; i < array.arraySize; i++)
            {
                var row = array.GetArrayElementAtIndex(i);
                var id = row.FindPropertyRelative("id");
                var name = row.FindPropertyRelative("displayName");
                string title = string.IsNullOrWhiteSpace(name.stringValue) ? $"{label} {i + 1}" : name.stringValue;
                row.isExpanded = EditorGUILayout.Foldout(row.isExpanded, title, true);
                if (!row.isExpanded) continue;
                EditorGUI.indentLevel++;
                using (new EditorGUI.DisabledScope(characters && i == 0))
                    EditorGUILayout.PropertyField(id, new GUIContent("ID"));
                EditorGUILayout.PropertyField(name, new GUIContent("Tên"));
                foreach (string property in characters
                    ? new[] { "prefab", "thumbnail", "scale", "offset", "yawOffset" }
                    : new[] { "price", "description", "thumbnail" })
                    EditorGUILayout.PropertyField(row.FindPropertyRelative(property));
                EditorGUI.indentLevel--;
            }
        }

        private static bool Configured(MainHubCharacterCatalog.Product item) =>
            item != null && (!string.IsNullOrWhiteSpace(item.id) || !string.IsNullOrWhiteSpace(item.displayName) ||
                item.price != 0 || !string.IsNullOrWhiteSpace(item.description));

        private static string Validate(MainHubCharacterCatalog catalog)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in catalog.Characters)
                if (item == null || !MainHubCharacterCatalog.ValidCharacterId(item.id) || !ids.Add(item.id))
                    return "ID mẫu phải khác nhau, dùng tối đa 24 ký tự a-z, 0-9, dấu gạch ngang hoặc gạch dưới.";
            if (catalog.Characters.FirstOrDefault()?.id != MainHubCharacterCatalog.DefaultId)
                return "Mẫu đầu tiên phải có mã 001.";

            ids.Clear();
            foreach (var item in catalog.Products.Where(Configured))
            {
                if (!MainHubCharacterCatalog.ValidId(item.id) || !ids.Add(item.id))
                    return "ID vật phẩm phải khác nhau, dùng tối đa 24 ký tự a-z, 0-9, dấu gạch ngang hoặc gạch dưới.";
                if (string.IsNullOrWhiteSpace(item.displayName) || item.displayName.Trim().Length > 80 ||
                    (item.description?.Length ?? 0) > 400 || item.price < 0)
                    return $"Kiểm tra tên (1–80 ký tự), mô tả (tối đa 400 ký tự) và giá của {item.id}.";
            }
            return null;
        }

        private static string Publish(MainHubCharacterCatalog catalog, string path)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var data = new ServerCatalog
                {
                    characterIds = catalog.Characters.Where(c => c.prefab != null ||
                        c.id == MainHubCharacterCatalog.DefaultId).Select(c => c.id).ToArray(),
                    products = catalog.Products.Where(Configured).Select(p => new ServerProduct
                    {
                        id = p.id, name = p.displayName.Trim(), description = p.description ?? "", price = p.price
                    }).ToArray()
                };
                string json = JsonUtility.ToJson(data, true);
                if (File.Exists(path) && File.ReadAllText(path) == json) return null;
                File.WriteAllText(temp, json);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return null;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return "Không ghi được danh mục máy chủ. " + error.Message;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static string PreviewPath(string catalogPath, string id) =>
            Path.ChangeExtension(catalogPath, null) + "-" + id + ".png";

        private static string SourceKey(GameObject prefab)
        {
            if (prefab == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab, out string guid, out long local))
                return null;
            return $"{guid}:{local}";
        }

        private static bool NeedsThumbnail(MainHubCharacterCatalog.Character item, string catalogPath, bool force)
        {
            if (item == null || !MainHubCharacterCatalog.ValidCharacterId(item.id)) return false;
            string source = SourceKey(item.prefab);
            if (source == null) return false;
            if (item.thumbnail == null) return force || item.generatedFrom != "unavailable:" + source;
            return AssetDatabase.GetAssetPath(item.thumbnail) == PreviewPath(catalogPath, item.id) &&
                (force || (item.generatedFrom != source && item.generatedFrom != "unavailable:" + source));
        }

        private static void ScheduleThumbnails(MainHubCharacterCatalog catalog, bool onlyIfNeeded = false)
        {
            if (generating && onlyIfNeeded) return;
            string assetPath = AssetDatabase.GetAssetPath(catalog);
            var jobs = catalog.Characters
                .Where(c => NeedsThumbnail(c, assetPath, !onlyIfNeeded))
                .Select(c => (id: c.id, prefab: c.prefab)).ToArray();
            if (jobs.Length == 0) return;
            if (generating)
            {
                queued = catalog;
                return;
            }

            generating = true;
            int index = 0;
            double deadline = EditorApplication.timeSinceStartup + 6d;
            EditorApplication.update += Update;

            void Update()
            {
                if (catalog == null || EditorApplication.isPlayingOrWillChangePlaymode || index == jobs.Length)
                {
                    Stop();
                    return;
                }

                var (id, prefab) = jobs[index];
                var character = catalog.Find(id);
                string path = PreviewPath(assetPath, id);
                if (character == null || character.prefab != prefab || prefab == null ||
                    (character.thumbnail != null && AssetDatabase.GetAssetPath(character.thumbnail) != path))
                {
                    Next();
                    return;
                }

                var preview = AssetPreview.GetAssetPreview(prefab);
                if (preview == null && EditorApplication.timeSinceStartup < deadline) return;

                try
                {
                    if (preview != null)
                    {
                        File.WriteAllBytes(path, ReadPreview(preview));
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.mipmapEnabled = false;
                        importer.alphaIsTransparency = true;
                        importer.SaveAndReimport();
                        character.thumbnail = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    }
                    character.generatedFrom = (preview == null ? "unavailable:" : "") + SourceKey(prefab);
                    EditorUtility.SetDirty(catalog);
                    if (preview == null)
                        Debug.LogWarning($"Unity chưa tạo được ảnh mẫu {id}. Có thể tự gán Sprite vào Thumbnail.", catalog);
                    Next();
                }
                catch (Exception error)
                {
                    Debug.LogException(error, catalog);
                    Stop();
                }
            }

            void Next()
            {
                index++;
                deadline = EditorApplication.timeSinceStartup + 6d;
            }

            void Stop()
            {
                EditorApplication.update -= Update;
                generating = false;
                AssetDatabase.SaveAssets();
                var next = queued;
                queued = null;
                if (next != null && !EditorApplication.isPlayingOrWillChangePlaymode)
                    ScheduleThumbnails(next, onlyIfNeeded: true);
            }
        }

        private static byte[] ReadPreview(Texture2D preview)
        {
            RenderTexture previous = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(preview.width, preview.height, 0, RenderTextureFormat.ARGB32);
            var image = new Texture2D(preview.width, preview.height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(preview, buffer);
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, preview.width, preview.height), 0, 0);
                return image.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(buffer);
                DestroyImmediate(image);
            }
        }
    }
}
