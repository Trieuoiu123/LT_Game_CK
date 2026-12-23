using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using EcoGuardian.Core;
namespace EcoGuardian.Tests
{
    public class SaveSerializationTests
    {
        [Test]public void JsonRoundTripKeepsBestStarsAndPurchases()
        {
            var save=new SaveData();save.Complete(1,3);save.Complete(1,1);save.CompleteHard(1);save.RecordEndless(12);save.Buy(0);
            var loaded=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));loaded.Sanitize();
            Assert.AreEqual(3,loaded.stars[0]);Assert.IsTrue(loaded.upgrades[0]);Assert.IsTrue(loaded.hardCleared[0]);Assert.AreEqual(12,loaded.bestEndlessWave);Assert.AreEqual(0,loaded.Available);Assert.AreEqual(2,loaded.unlocked);
        }

        [Test]public void CorruptPrimarySaveRecoversFromBackup()
        {
            string dir=Path.Combine(Path.GetTempPath(),"EcoGuardianSaveTest_"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try{
                string path=Path.Combine(dir,"eco-guardian-save.json");
                var backup=new SaveData();backup.Complete(1,3);backup.Complete(2,2);backup.Buy(1);
                File.WriteAllText(path+".bak",JsonUtility.ToJson(backup,true));
                File.WriteAllText(path,"{corrupted_json: [");
                var recovered=GuardianGame.LoadSaveFromDisk(path,out string warning);
                Assert.AreEqual(3,recovered.unlocked);
                Assert.AreEqual(3,recovered.stars[0]);
                Assert.AreEqual(2,recovered.stars[1]);
                Assert.IsTrue(recovered.upgrades[1]);
                Assert.IsTrue(warning.Contains(".bak"));
                var restoredDisk=JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                Assert.AreEqual(3,restoredDisk.unlocked);
            }finally{
                if(Directory.Exists(dir))Directory.Delete(dir,true);
            }
        }
    }
}
