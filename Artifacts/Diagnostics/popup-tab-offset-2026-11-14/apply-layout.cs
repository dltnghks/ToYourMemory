const string templatePath="Assets/04.Prefabs/UI/Popup/Common/PopupLayoutTemplate.prefab";
var template=UnityEditor.PrefabUtility.LoadPrefabContents(templatePath);
try{var layout=template.GetComponentInChildren<PopupTabLayout>(true);var so=new UnityEditor.SerializedObject(layout);so.FindProperty("followingTabsOffsetY").floatValue=2f;so.ApplyModifiedPropertiesWithoutUndo();UnityEditor.PrefabUtility.SaveAsPrefabAsset(template,templatePath);}finally{UnityEditor.PrefabUtility.UnloadPrefabContents(template);}
const string path="Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab";
var root=UnityEditor.PrefabUtility.LoadPrefabContents(path);
try{
var layout=root.GetComponentInChildren<PopupTabLayout>(true);layout.SlotLayout.spacing=3f;var so=new UnityEditor.SerializedObject(layout);so.FindProperty("selectedOffsetX").floatValue=-18f;so.ApplyModifiedPropertiesWithoutUndo();layout.RefreshLayout();UnityEditor.PrefabUtility.SaveAsPrefabAsset(root,path);
return new{spacing=layout.SlotLayout.spacing,selectedOffsetX=so.FindProperty("selectedOffsetX").floatValue,followingOffset=layout.FollowingTabsOffsetY,tabs=layout.Tabs.Select(t=>new{t.name,pos=((UnityEngine.RectTransform)t.transform).anchoredPosition.ToString()}).ToArray()};
}finally{UnityEditor.PrefabUtility.UnloadPrefabContents(root);}
