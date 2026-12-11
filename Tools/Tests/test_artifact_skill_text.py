from pathlib import Path
import json
import unittest


ROOT = Path(__file__).resolve().parents[2] / "Localization"
SKILLS = {"TalismanCrossbow":"Talisman", "Spiritwood":"Spiritwood", "Codex":"Codex", "CalamityCase":"Calamity",
          "HeavenLaw":"HeavenLaw", "SectCrossbow":"Sect", "MedicineCauldron":"Cauldron",
          "Decree":"Decree", "ThunderArray":"Discharge", "Arbalest":"StarSplit"}


def strings(folder, language):
    lines = (ROOT / folder / (language + ".hjson")).read_text(encoding="utf8").splitlines()
    return {key.strip(): value.strip() for key, _, value in
            (line.partition(":") for line in lines) if value.strip().startswith('"')}


class ArtifactSkillText(unittest.TestCase):
    def test_named_skills_and_route(self):
        for language in ("en-US", "zh-Hans"):
            names = strings("skills", language)
            for folder, suffix in (("refinement", "Awakened"), ("dao-artifacts", "Tooltip")):
                texts = strings(folder, language)
                for key, skill in SKILLS.items():
                    with self.subTest(language=language, folder=folder, item=key):
                        text = texts[key + suffix]
                        self.assertNotIn(names[skill], ('""', ""))
                        self.assertEqual(text.count("{$Mods.XianXia.Skills." + skill + "}"), 1)
                        self.assertNotRegex(text.lower(), "no active skill|无主动技能")
                        self.assertEqual(text.count("{0}"), int(folder == "dao-artifacts"))

    def test_normal_use_and_skill_have_different_effects(self):
        for language, normal, energy, deploy in (
                ("en-US", "normal shots", "using spiritual energy", "normal deployment"),
                ("zh-Hans", "普通攻击", "需要灵气和可用箭矢", "普通部署")):
            items = json.loads((ROOT / "talisman-ammo" / (language + ".hjson")).read_text(encoding="utf8"))
            self.assertIn(normal, items["Mods"]["XianXia"]["Items"]["TalismanCrossbow"]["Tooltip"].lower())
            for folder, suffix in (("refinement", "Awakened"), ("dao-artifacts", "Tooltip")):
                texts = strings(folder, language)
                shot = texts["TalismanCrossbow" + suffix].lower()
                self.assertIn(normal, shot)
                self.assertIn(energy, shot)
                self.assertIn(deploy, texts["MedicineCauldron" + suffix].lower())


if __name__ == "__main__":
    unittest.main()
