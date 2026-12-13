using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HorizonOpticsCheck
{
    static void Require(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException(message);
    }

    public static void Run()
    {
        var report=new List<string>();
        for(int i=0;i<PrismVenueWorlds.Ids.Length;i++)
        {
            var scene=EditorSceneManager.OpenScene(PrismVenueWorlds.ScenePath(i));
            var fx=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<PrismStageEffects>(true)).Single();
            var row=fx.blinders;
            var washes=fx.stageWashes;
            Require(row && washes,scene.name+" missing saved optics receiver");
            Require(row.transform.parent==fx.transform && washes.transform.parent==fx.transform,scene.name+" misplaced bank");
            foreach(var material in new[]{row.sharedMaterial,washes.sharedMaterial})
            {
                var shader=material.shader;
                if(ShaderUtil.ShaderHasError(shader))
                {
                    var messages=ShaderUtil.GetShaderMessages(shader).Select(m=>m.file+":"+m.line+" "+m.platform+" "+m.message+" "+m.messageDetails);
                    throw new InvalidDataException(scene.name+" | "+shader.name+" | "+string.Join("\n",messages));
                }
            }
            Require(washes.sharedMaterial.shader.name=="ArmoniaWorldLight/Stage washes",scene.name+" wash material");
            var rowMesh=row.GetComponent<MeshFilter>().sharedMesh;
            var parts=new List<Vector2>();rowMesh.GetUVs(1,parts);
            var vertices=rowMesh.vertices;
            var centres=new List<Vector3>();
            for(int q=0;q<parts.Count;q+=4)
                if(Mathf.Approximately(parts[q].y,1f))
                    centres.Add(row.transform.TransformPoint((vertices[q]+vertices[q+2])*.5f));
            Require(centres.Count==16,scene.name+" count of individual lenses");
            float pitch=Vector3.Distance(centres[0],centres[1]);
            float lensDiameter=(.34f*.80f)*Mathf.Abs(row.transform.lossyScale.y);
            var axis=(centres[15]-centres[0]).normalized;
            for(int j=1;j<centres.Count;j++)
            {
                float gap=Vector3.Distance(centres[j],centres[j-1]);
                Require(Mathf.Abs(gap-pitch)<.002f && Vector3.Cross(centres[j]-centres[0],axis).magnitude<.002f,scene.name+" straight evenly spaced row");
            }
            Require(pitch>lensDiameter*2,scene.name+" cramped optical row");
            var mesh=washes.GetComponent<MeshFilter>().sharedMesh;
            var rays=new List<Vector4>();mesh.GetUVs(1,rays);
            var shafts=new int[3];int pools=0;
            for(int q=0;q<rays.Count;q+=4)
            {
                if(rays[q].z==0f)shafts[(int)rays[q].x]++;
                if(rays[q].z==1f)pools++;
            }
            Require(shafts.SequenceEqual(new[]{ArmoniaWashGeometry.DeckCount,ArmoniaWashGeometry.CrossCount,ArmoniaWashGeometry.GrazeCount}) && pools==ArmoniaWashGeometry.DeckCount+ArmoniaWashGeometry.CrossCount,scene.name+" wash distribution");
            Require(washes.GetComponentsInChildren<Light>(true).Length==0,scene.name+" wash isolated from avatar-only lights");
            var verse=ArmoniaWashLook.BankWeights(1);var chorus=ArmoniaWashLook.BankWeights(4);
            Require(verse.x>verse.y*5 && chorus.y>verse.y*5 && chorus.z>verse.z*2,scene.name+" cue differentiation");
            report.Add(scene.name+" | 16 compact single lenses in a horizontal row; pitch "+pitch.ToString("F2")+" m, optical face "+lensDiameter.ToString("F2")+" m, span "+Vector3.Distance(centres[0],centres[15]).ToString("F2")+" m. Deck 10 / cross 6 / graze 8, 16 pools, 1 wash renderer. Shaders compile. No avatar light added.");
        }
        Directory.CreateDirectory("QA/Horizon");
        File.WriteAllLines("QA/Horizon/Optics.txt",report);
    }
}
