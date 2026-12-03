using System;
using System.IO;
using FloodFill.ThreeD;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class TutorialRegressionVerification
    {
        public static void CompilePlayersBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            PlayerSettings.companyName="FloodTutorialCompilation";PlayerSettings.productName="Disposable";
            ProfilePaths.SetEditorTestRoot(Path.Combine(ProfilePaths.TestBase,"tutorial-compile-"+Guid.NewGuid().ToString("N")));
            GameBalanceVerification.CompilePlayersBatch();EditorApplication.Exit(0);
        }
    }
}
