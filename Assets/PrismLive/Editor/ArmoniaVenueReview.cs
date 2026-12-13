using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class ArmoniaVenueReview
{
    public static void Build()
    {
        Run();
        PrismVenueWorlds.BuildSweepWorlds();
    }

    public static void Run()
    {
        string dir="QA/Armonia";Directory.CreateDirectory(dir);
        Environment.SetEnvironmentVariable("PRISM_FIXTURE_QA",Path.GetFullPath(dir));
        PrismAtelierInspection.Capture();
        var report=new List<string>();
        for(int i=0;i<3;i++)
        {
            var scene=EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(i));
            var roots=scene.GetRootGameObjects();
            var desk=roots.SelectMany(g=>g.GetComponentsInChildren<PrismDesk>(true)).Single();
            var fx=roots.SelectMany(g=>g.GetComponentsInChildren<PrismStageEffects>(true)).Single();
            var arena=roots.SelectMany(g=>g.GetComponentsInChildren<PrismArenaRig>(true)).Single();
            if(!desk.mixSurface || !desk.mixStatus || !desk.mixTab || desk.mixLevels.Length!=6 ||
               desk.mixLevels.Any(t=>!t) || !fx.blinders || !fx.blinders.sharedMaterial.shader.isSupported)
                throw new InvalidDataException(scene.name+" unresolved lighting or FOH controls");
            var keys=desk.mixSurface.GetComponentsInChildren<Button>(true);
            var udon=UdonSharpEditorUtility.GetBackingUdonBehaviour(desk);
            if(keys.Length!=22 || keys.Any(key=>key.onClick.GetPersistentEventCount()!=1 || key.onClick.GetPersistentTarget(0)!=udon))
                throw new InvalidDataException(scene.name+" incomplete FOH page");
            var mask=ArmoniaVenueInstall.AvatarMask;
            var cast=roots.SelectMany(g=>g.GetComponentsInChildren<PrismPerformerRig>(true)).Single();
            int spots=desk.rig.stageKeys.Length+cast.lamps.Length;
            if(!desk.avatarMixText || !desk.avatarFill || desk.avatarFill.cullingMask!=mask ||
               desk.mixSettings.Length!=22 || spots<6 || desk.avatarCopies.Length!=spots || desk.avatarSources.Length!=spots)
                throw new InvalidDataException(scene.name+" incomplete avatar light bank");
            for(int slot=0;slot<desk.avatarCopies.Length;slot++)
                if(desk.avatarCopies[slot].transform.parent!=desk.avatarSources[slot].transform ||
                   desk.avatarCopies[slot].cullingMask!=mask || (desk.avatarSources[slot].cullingMask & mask)!=0)
                    throw new InvalidDataException(scene.name+" misrouted avatar light "+slot);
            var lights=roots.SelectMany(r=>r.GetComponentsInChildren<Light>(true));
            if(lights.Any(lamp=>lamp!=desk.avatarFill && !desk.avatarCopies.Contains(lamp) && (lamp.cullingMask&mask)!=0))
                throw new InvalidDataException(scene.name+" unexpected light on avatar layers");
            foreach(int index in new[]{0,6})
            {
                var mesh=arena.hardware[index].GetComponent<MeshFilter>().sharedMesh;
                var expected=PrismFixtureModels.Bank(index/6);
                if(mesh.vertexCount!=expected.vertexCount || !Mathf.Approximately(mesh.vertices[0].y,expected.vertices[0].y))
                    throw new InvalidDataException(scene.name+" venue model differs from the authored fixture");
            }
            report.Add("PASS "+scene.name+" | profile and seven-emitter wash, blinder reflectors, 22 FOH buttons, 22 mix parameters, "+spots+" avatar-only spots + fill; remote/local/mirror layers isolated from stage lights");
        }
        File.WriteAllLines(dir+"/VenueBindings.txt",report);
    }
}
