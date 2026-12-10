using AppleAuth.Editor;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

// iOS 빌드가 끝나면 Xcode 프로젝트에 "Sign in with Apple" 기능을 자동으로 켜 줌
// (안 켜면 아이폰에서 Apple 로그인 창이 뜨지 않음)
public static class SignInWithApplePostprocessor
{
  const string ENTITLEMENTS_FILE_NAME = "Entitlements.entitlements";

  [PostProcessBuild(1)]
  public static void OnPostProcessBuild(BuildTarget target, string buildPath)
  {
    if (target != BuildTarget.iOS)
      return;

    string projectPath = PBXProject.GetPBXProjectPath(buildPath);
    PBXProject project = new PBXProject();
    project.ReadFromString(System.IO.File.ReadAllText(projectPath));

    ProjectCapabilityManager capabilityManager = new ProjectCapabilityManager(
      projectPath, ENTITLEMENTS_FILE_NAME, null, project.GetUnityMainTargetGuid());
    capabilityManager.AddSignInWithAppleWithCompatibility();
    capabilityManager.WriteToFile();
  }
}
