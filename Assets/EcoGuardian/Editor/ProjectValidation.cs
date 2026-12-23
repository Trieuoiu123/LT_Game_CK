using System;
using UnityEditor;
using UnityEngine;
namespace EcoGuardian.Editor
{
    public static class ProjectValidation
    {
        [MenuItem("Eco Guardian/Validate Asset Imports")]
        public static void Validate()
        {
            foreach(string name in new[]{
                "thorn","frost","bloom","bomb","poison","ancient",
                "turrets-painted","battlefield-painted","props-painted","fx-spritesheet",
                "enemy_scout","enemy_lumber","enemy_drone","enemy_bulldozer","enemy_jammer",
                "enemy_heavy","enemy_toxic","enemy_fire","enemy_titan",
                "kenney_130","kenney_245","kenney_250"})
                if(Resources.Load<Texture2D>("Art/"+name)==null)throw new Exception("Missing artwork: "+name);
            foreach(string name in new[]{
                "forest","hit","plant","wave",
                "ui_click","tower_upgrade","tower_sell","skill_cast","boss_warning","victory","defeat",
                "bgm_menu","bgm_battle","bgm_boss","ambience_stream",
                "shoot_thorn","shoot_frost","shoot_poison","proj_hit","bomb_explode","enemy_die"})
                if(Resources.Load<AudioClip>("Audio/"+name)==null)throw new Exception("Missing audio: "+name);
            if(Resources.Load<Font>("Fonts/GuardianSans")==null)throw new Exception("Missing Vietnamese font");
            Debug.Log("Eco Guardian: all required asset imports resolved.");
        }
    }
}
