const string path="Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab";
var hint=UnityEditor.AssetDatabase.LoadAssetAtPath<ToggleSettingOptionDefinition>("Assets/08.ScriptableObjects/UI/Settings/Options/Toggle/AutoHint.asset");
var hintSO=new UnityEditor.SerializedObject(hint);hintSO.FindProperty("displayName").stringValue="할 일 목록";hintSO.ApplyModifiedPropertiesWithoutUndo();UnityEditor.EditorUtility.SetDirty(hint);
const string definitionPath="Assets/08.ScriptableObjects/UI/Settings/Options/Toggle/OutlineEffects.asset";
var outline=UnityEditor.AssetDatabase.LoadAssetAtPath<ToggleSettingOptionDefinition>(definitionPath);
if(outline==null){outline=UnityEngine.ScriptableObject.CreateInstance<ToggleSettingOptionDefinition>();UnityEditor.AssetDatabase.CreateAsset(outline,definitionPath);}
var so=new UnityEditor.SerializedObject(outline);so.FindProperty("optionId").intValue=(int)SettingOptionId.OutlineEffects;so.FindProperty("displayName").stringValue="아웃라인 효과";so.FindProperty("isAvailable").boolValue=true;so.ApplyModifiedPropertiesWithoutUndo();UnityEditor.EditorUtility.SetDirty(outline);
var root=UnityEditor.PrefabUtility.LoadPrefabContents(path);
try{
var page=root.GetComponentsInChildren<SettingPageView>(true).First(x=>x.name=="GamePage");
var old=page.GetComponentsInChildren<SettingToggleOption>(true).Single(x=>x.OptionId==SettingOptionId.AutoHint);
var row=page.GetComponentsInChildren<SettingToggleOption>(true).FirstOrDefault(x=>x.OptionId==SettingOptionId.OutlineEffects);
if(row==null){var source=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/04.Prefabs/UI/Popup/UISetting/Elements/SettingToggleElement.prefab");row=((UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(source,page.transform)).GetComponent<SettingToggleOption>();}
row.name="ToggleElement - 아웃라인 효과";row.SetDefinition(outline);row.gameObject.SetActive(true);
var rect=(UnityEngine.RectTransform)row.transform;var oldRect=(UnityEngine.RectTransform)old.transform;rect.anchorMin=oldRect.anchorMin;rect.anchorMax=oldRect.anchorMax;rect.pivot=oldRect.pivot;rect.sizeDelta=oldRect.sizeDelta;rect.localScale=oldRect.localScale;
row.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
old.name="ToggleElement - 할 일 목록";
var title=old.GetComponentsInChildren<TMPro.TMP_Text>(true).First(x=>x.name=="ElementTitle");title.text="할 일 목록";
var newTitle=row.GetComponentsInChildren<TMPro.TMP_Text>(true).First(x=>x.name=="ElementTitle");newTitle.text="아웃라인 효과";newTitle.font=title.font;newTitle.fontSharedMaterial=title.fontSharedMaterial;newTitle.fontSize=title.fontSize;newTitle.color=title.color;newTitle.enableAutoSizing=title.enableAutoSizing;
row.Initialize("아웃라인 효과",true,null);
var activeRows=Enumerable.Range(0,page.transform.childCount).Select(i=>page.transform.GetChild(i)).Where(x=>x.gameObject.activeSelf).ToArray();
for(int i=0;i<activeRows.Length;i++){var bg=activeRows[i].Find("Background").GetComponent<UnityEngine.UI.Image>();bg.sprite=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Sprite>("Assets/06.UI/MainUI/Setting_Album_Inventory/Setting/Element/GUI_UI_SettingList_0"+(i%2==0?"1":"2")+".png");}
UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((UnityEngine.RectTransform)page.transform);
UnityEditor.PrefabUtility.SaveAsPrefabAsset(root,path);
return activeRows.Select(x=>new{x.name,pos=((UnityEngine.RectTransform)x).anchoredPosition.ToString(),source=UnityEditor.PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(x.gameObject)}).ToArray();
}finally{UnityEditor.PrefabUtility.UnloadPrefabContents(root);UnityEditor.AssetDatabase.SaveAssetIfDirty(hint);UnityEditor.AssetDatabase.SaveAssetIfDirty(outline);}
