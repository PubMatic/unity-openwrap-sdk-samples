#if UNITY_IOS
/*
* PubMatic Inc. ("PubMatic") CONFIDENTIAL
* Unpublished Copyright (c) 2006-2025 PubMatic, All Rights Reserved.
*
* NOTICE:  All information contained herein is, and remains the property of PubMatic. The intellectual and technical concepts contained
* herein are proprietary to PubMatic and may be covered by U.S. and Foreign Patents, patents in process, and are protected by trade secret or copyright law.
* Dissemination of this information or reproduction of this material is strictly forbidden unless prior written permission is obtained
* from PubMatic.  Access to the source code contained herein is hereby forbidden to anyone except current PubMatic employees, managers or contractors who have executed
* Confidentiality and Non-disclosure agreements explicitly covering such access or to such other persons whom are directly authorized by PubMatic to access the source code and are subject to confidentiality and nondisclosure obligations with respect to the source code.
*
* The copyright notice above does not evidence any actual or intended publication or disclosure  of  this source code, which includes
* information that is confidential and/or proprietary, and is a trade secret, of  PubMatic.   ANY REPRODUCTION, MODIFICATION, DISTRIBUTION, PUBLIC  PERFORMANCE,
* OR PUBLIC DISPLAY OF OR THROUGH USE  OF THIS  SOURCE CODE  WITHOUT  THE EXPRESS WRITTEN CONSENT OF PUBMATIC IS STRICTLY PROHIBITED, AND IN VIOLATION OF APPLICABLE
* LAWS AND INTERNATIONAL TREATIES.  THE RECEIPT OR POSSESSION OF  THIS SOURCE CODE AND/OR RELATED INFORMATION DOES NOT CONVEY OR IMPLY ANY RIGHTS
* TO REPRODUCE, DISCLOSE OR DISTRIBUTE ITS CONTENTS, OR TO MANUFACTURE, USE, OR SELL ANYTHING THAT IT  MAY DESCRIBE, IN WHOLE OR IN PART.
*/

using System;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEditor.iOS.Xcode.Extensions;

public class POBOpenWrapSDKPostProcessBuildiOS
{
#if !UNITY_2019_3_OR_NEWER
        private const string UnityMainTargetName = "Unity-iPhone";
#endif

    // Set priority of embedding dynamic framework here. It must be done after Podfile generation.
    private const int EmbeddDynamicFrameworkPriority = 91;

    // Pod details
    private const string PodfileName = "Podfile";
    private const string PodsDirectory = "/Pods";

    // Podfile targets
    private const string PodfileUnityIphoneTarget = "target 'Unity-iPhone' do";
    private const string PodfileUseFrameworks = "use_frameworks!";
    private const string PodfileUseFrameworksDynamic = "use_frameworks! :linkage => :dynamic";
    private const string PodfileUseFrameworksStatic = "use_frameworks! :linkage => :static";

    // OpenWrap SDK dynamic frameworks
    private const string owsdkPodDirFrameworkPath = "/OpenWrapSDK/OpenWrapSDK/";
    private const string owsdkFramework = "OpenWrapSDK.xcframework";
    private const string omsdkFramework = "OMSDK_Pubmatic.xcframework";

    [PostProcessBuild (EmbeddDynamicFrameworkPriority)]
    public static void OnPostprocessBuild(BuildTarget buildTarget, string buildPath)
    {
        // Add OpenWrap SDK's dynamic frameworks manually in Embeded frameworks settings of xcode project if required.
        // Get Xcode project file path
        if (buildPath != null)
        {
            // Check if it is required to embedd dynamic frameworks
            bool shouldEmbeddDynamicFramework = ShouldEmbeddDynamicFramework(buildPath);
            if (!shouldEmbeddDynamicFramework) return;

            // Need to embedd dynamic frameworks, so continue.
            string projPath = PBXProject.GetPBXProjectPath(buildPath);
            PBXProject pbxProj = new PBXProject();

            pbxProj.ReadFromString(File.ReadAllText(projPath));

            // Search for "UnityFramework" target
#if UNITY_2019_3_OR_NEWER
            string unityMainTargetGuid = pbxProj.GetUnityMainTargetGuid();
#else
            var unityMainTargetGuid = pbxProj.TargetGuidByName(UnityMainTargetName);
#endif

            if (unityMainTargetGuid != null)
            {
                // Get path for Pods directory
                string podsDirPath = buildPath + PodsDirectory;
                if (!Directory.Exists(podsDirPath)) return;

#if UNITY_2019_3_OR_NEWER
                // Add OpenWrap SDK frameworks in Embeded frameworks
                // Get list of all dynamic frameworks distributed with OpenWrap SDK.
                string[] owsdkFrameworks = GetDynamicFrameworksList();

                foreach(string frameworkPath in owsdkFrameworks)
                {
                    // Get complete path for the framework
                    string podFrameworkPath = podsDirPath + frameworkPath;
                    string owsdkFileGuid = pbxProj.AddFile(podFrameworkPath, "Frameworks/" + podFrameworkPath);
                    pbxProj.AddFileToEmbedFrameworks(unityMainTargetGuid, owsdkFileGuid);
                }
#endif
                pbxProj.SetBuildProperty(unityMainTargetGuid, "LD_RUNPATH_SEARCH_PATHS", "$(inherited) @executable_path/Frameworks");
                pbxProj.AddBuildProperty(unityMainTargetGuid, "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "YES");
                pbxProj.AddBuildProperty(unityMainTargetGuid, "CLANG_ENABLE_MODULES", "YES");

                // Update the Xcode project file at it's path
                pbxProj.WriteToFile(projPath);
            }
        }
    }

    // Get list of all dynamic frameworks distributed with OpenWrap SDK 
    private static string[] GetDynamicFrameworksList()
    {
        string[] owsdkFrameworks = {
            owsdkPodDirFrameworkPath + owsdkFramework,
            owsdkPodDirFrameworkPath + omsdkFramework
        };
        return owsdkFrameworks;
    }
    
    // Check if it is required to embedd dynamic framework
    private static bool ShouldEmbeddDynamicFramework(string projectPath)
    {
        // Check if Podfile exists
        string podfilePath = Path.Combine(projectPath, PodfileName);
        if (!File.Exists(podfilePath)) return false;

        // Read Podfile content
        string[] lines = File.ReadAllLines(podfilePath);

        // Case 1: If Unity-iPhone target is not available (case with Unity version < 2019)
        // then need to add dyanmic framework in Embedded frameworks
        string[] matchingLines = Array.FindAll(lines, line => line.Contains(PodfileUnityIphoneTarget));
        if (matchingLines.Length == 0) return true;

        // Case 2: If Unity-iPhone target is available, but "use_frameworks! :linkage => :static" is NOT added in Podfile.
        // It covers below cases:
        // Case 2.1: Podfile contains use_frameworks!
        // Case 2.2: Podfile contains use_frameworks! :linkage => :dynamic
        int indexUseFrameworksStatic = Array.FindIndex(lines, line => line.Contains(PodfileUseFrameworksStatic));
        if (indexUseFrameworksStatic == -1) return false;

        // Case 3: If Unity-iPhone target is available, but "use_frameworks! :linkage => :static" line is added with or without below:
        // 1. use_frameworks! :linkage => :static is added in Podfile AND
        // 2. use_frameworks! is added in Podfile OR
        // 3. use_frameworks! :linkage => :dynamic is added in Podfile
        // then we need to add dyanmic framework in Embedded frameworks
        int indexUseFrameworks = Array.FindIndex(lines, line => line.Trim() == PodfileUseFrameworks);
        int indexUseFrameworksDynamic = Array.FindIndex(lines, line => line.Contains(PodfileUseFrameworksDynamic));

        // If multiple of these lines are present in Podfile, CocoaPods uses the last line.
        // If use_frameworks! :linkage => :static is at the last, then we need to add dyanmic framework in Embedded frameworks.
        return indexUseFrameworksStatic > indexUseFrameworks && indexUseFrameworksStatic > indexUseFrameworksDynamic;
    }

}
#endif