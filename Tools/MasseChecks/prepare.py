from pathlib import Path
root=Path(__file__).resolve().parents[2]
src=root/'Assets/Practice/TutorialInfo/Scripts/TableSet06/Sight/Vital/ClothPhysics.cs'
s=src.read_text(encoding='utf-8-sig')
assert s.count('Physics.gravity.magnitude')==1
# Only replace Unity's native gravity getter. All cloth integration is production code.
(root/'Tools/MasseChecks/GeneratedCloth.cs').write_text(s.replace('Physics.gravity.magnitude','9.81f'),encoding='utf-8')
