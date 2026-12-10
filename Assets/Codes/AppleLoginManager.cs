using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using AppleAuth;
using AppleAuth.Enums;
using AppleAuth.Interfaces;
using AppleAuth.Native;
using Firebase.Auth;

// 아이폰의 Apple 로그인 창을 띄우고, 받은 증명서를 Firebase에 넘기는 관리자
// FirebaseManager와 같은 오브젝트에 붙여서 씬이 바뀌어도 살아 있게 함
public class AppleLoginManager : MonoBehaviour
{
  public static AppleLoginManager Instance { get; private set; }

  const string LOG_PREFIX = "[Apple]";
  const string APPLE_PROVIDER_ID = "apple.com";
  const int NONCE_LENGTH = 32;
  const string NONCE_CHARACTERS = "0123456789ABCDEFGHIJKLMNOPQRSTUVXYZabcdefghijklmnopqrstuvwxyz-._";

  IAppleAuthManager appleAuthManager;

  // 이 기기에서 Apple 로그인을 쓸 수 있는지 (아이폰만 가능, 에디터는 불가)
  public bool IsSupported => appleAuthManager != null;

  void Awake()
  {
    if (Instance != null)
    {
      Destroy(this);
      return;
    }
    Instance = this;
  }

  void Start()
  {
    if (AppleAuthManager.IsCurrentPlatformSupported)
      appleAuthManager = new AppleAuthManager(new PayloadDeserializer());
  }

  void Update()
  {
    // 플러그인이 아이폰의 대답을 받으려면 매 프레임 불러 줘야 함
    appleAuthManager?.Update();
  }

  // Apple 로그인 시작. 끝나면 onComplete(성공 여부)를 부름
  public void Login(Action<bool> onComplete)
  {
    if (!IsSupported)
    {
      Debug.LogWarning($"{LOG_PREFIX} 이 기기에서는 Apple 로그인을 쓸 수 없어요 (아이폰에서 테스트)");
      onComplete?.Invoke(false);
      return;
    }

    // 증명서를 중간에 가로채 재사용하지 못하게 하는 1회용 비밀 값
    // Apple에는 암호화한 값을, Firebase에는 원래 값을 보내서 둘이 짝이 맞는지 확인함
    string rawNonce = GenerateRawNonce();
    string hashedNonce = ToSha256(rawNonce);

    AppleAuthLoginArgs loginArgs = new AppleAuthLoginArgs(LoginOptions.IncludeFullName, hashedNonce);

    appleAuthManager.LoginWithAppleId(loginArgs,
      credential =>
      {
        if (!(credential is IAppleIDCredential appleIdCredential) || appleIdCredential.IdentityToken == null)
        {
          Debug.LogError($"{LOG_PREFIX} 증명서를 받지 못했어요");
          onComplete?.Invoke(false);
          return;
        }

        // Firebase는 신분증(identityToken)과 함께 승인 코드(authorizationCode)도 있어야 Apple 응답을 믿어 줌
        string identityToken = Encoding.UTF8.GetString(appleIdCredential.IdentityToken);
        string authorizationCode = appleIdCredential.AuthorizationCode != null
          ? Encoding.UTF8.GetString(appleIdCredential.AuthorizationCode)
          : null;
        Credential firebaseCredential = OAuthProvider.GetCredential(APPLE_PROVIDER_ID, identityToken, rawNonce, authorizationCode);
        FirebaseManager.Instance.LinkOrSignInWithCredential(firebaseCredential, onComplete);
      },
      error =>
      {
        // 유저가 창을 닫아서 취소한 경우도 여기로 옴
        Debug.LogWarning($"{LOG_PREFIX} 로그인 취소 또는 실패: {error}");
        onComplete?.Invoke(false);
      });
  }

  static string GenerateRawNonce()
  {
    byte[] randomBytes = new byte[NONCE_LENGTH];
    using (RandomNumberGenerator randomGenerator = RandomNumberGenerator.Create())
      randomGenerator.GetBytes(randomBytes);

    StringBuilder nonceBuilder = new StringBuilder(NONCE_LENGTH);
    foreach (byte randomByte in randomBytes)
      nonceBuilder.Append(NONCE_CHARACTERS[randomByte % NONCE_CHARACTERS.Length]);
    return nonceBuilder.ToString();
  }

  static string ToSha256(string input)
  {
    using (SHA256 sha256 = SHA256.Create())
    {
      byte[] hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(input));
      StringBuilder hexBuilder = new StringBuilder();
      foreach (byte hashByte in hashBytes)
        hexBuilder.Append(hashByte.ToString("x2"));
      return hexBuilder.ToString();
    }
  }
}
