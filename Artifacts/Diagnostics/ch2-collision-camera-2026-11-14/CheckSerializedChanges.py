import json
import re
from pathlib import Path

project = Path(__file__).resolve().parents[3]
folder = Path(__file__).resolve().parent
before = (folder / 'CH02_Map.before.prefab.txt').read_text(encoding='utf-8')
after = (project / 'Assets/04.Prefabs/Chapter02/CH02_Map.prefab').read_text(encoding='utf-8')

def objects(text):
    result = {}
    for block in re.split(r'(?=^--- !u!)', text, flags=re.M):
        header = re.match(r'--- !u!(\d+) &(-?\d+)', block)
        if header:
            result[header.group(2)] = (int(header.group(1)), block.rstrip())
    return result

old = objects(before)
new = objects(after)
protected_types = {4, 23, 33, 108}
protected = [key for key, (kind, _) in old.items() if kind in protected_types]
changed = [key for key in protected if new.get(key) != old[key]]
removed = [old[key][0] for key in old.keys() - new.keys()]
added_keys = new.keys() - old.keys()
added = [new[key][0] for key in added_keys]
stripped = [key for key in added_keys if ' stripped' in new[key][1].splitlines()[0]]
components = [new[key][0] for key in added_keys if key not in stripped]
assert not changed, f'Changed transform/renderer/mesh/light: {changed}'
assert set(removed) <= {64, 65}, removed
# New renderer references and component owners expose existing nested prefab objects as stripped records.
assert all(new[key][0] in {1, 23} and 'm_CorrespondingSourceObject: {fileID: 0}' not in new[key][1] for key in stripped)
assert set(components) <= {64, 114}, components
assert len(removed) == 82 and len(components) == 294, (len(removed), len(components))
report = {'protectedObjects': len(protected), 'changedProtectedObjects': changed,
          'removedColliderComponents': len(removed), 'addedComponents': len(components),
          'addedMeshColliders': components.count(64), 'addedCameraOccluders': components.count(114),
          'nestedPrefabReferenceRecords': len(stripped)}
(folder / 'serialized-validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(json.dumps(report))
