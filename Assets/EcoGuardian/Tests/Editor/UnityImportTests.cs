using NUnit.Framework;
using UnityEngine;
namespace EcoGuardian.Tests
{
    public class UnityImportTests
    {
        [TestCase("thorn")][TestCase("frost")][TestCase("bloom")][TestCase("bomb")][TestCase("poison")][TestCase("ancient")]
        [TestCase("turrets-painted")][TestCase("battlefield-painted")][TestCase("props-painted")][TestCase("fx-spritesheet")]
        [TestCase("enemy_scout")][TestCase("enemy_lumber")][TestCase("enemy_drone")][TestCase("enemy_bulldozer")][TestCase("enemy_jammer")]
        [TestCase("enemy_heavy")][TestCase("enemy_toxic")][TestCase("enemy_fire")][TestCase("enemy_titan")]
        public void ArtworkImports(string name){Assert.NotNull(Resources.Load<Texture2D>("Art/"+name));}
        [TestCase("forest")][TestCase("hit")][TestCase("plant")][TestCase("wave")]
        [TestCase("ui_click")][TestCase("tower_upgrade")][TestCase("tower_sell")]
        [TestCase("skill_cast")][TestCase("boss_warning")][TestCase("victory")][TestCase("defeat")]
        [TestCase("bgm_menu")][TestCase("bgm_battle")][TestCase("bgm_boss")][TestCase("ambience_stream")]
        [TestCase("shoot_thorn")][TestCase("shoot_frost")][TestCase("shoot_poison")]
        [TestCase("proj_hit")][TestCase("bomb_explode")][TestCase("enemy_die")]
        public void AudioImports(string name){Assert.NotNull(Resources.Load<AudioClip>("Audio/"+name));}
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        public void EditableLevelAssetLoads(int stage){var level=Resources.Load<LevelData>("Levels/Level"+stage.ToString("00"));Assert.NotNull(level);Assert.AreEqual(stage,level.configuration.index);Assert.AreEqual(5,level.configuration.waves.Count);Assert.AreEqual(8+(stage-1)*2,level.configuration.pads.FindAll(p=>!p.polluted).Count);Assert.AreEqual(2,level.configuration.pads.FindAll(p=>p.trap&&!p.polluted).Count);}
        [Test]public void VietnameseFontImports(){Assert.NotNull(Resources.Load<Font>("Fonts/GuardianSans"));}
    }
}
