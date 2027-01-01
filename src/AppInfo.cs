using System.Reflection;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle(ClickLens.AppInfo.Name)]
[assembly: AssemblyProduct(ClickLens.AppInfo.Name)]
[assembly: AssemblyDescription("프레젠테이션 · 블로그용 마우스 도구")]
[assembly: AssemblyCopyright("Copyright © 2026 " + ClickLens.AppInfo.Author)]
[assembly: AssemblyVersion(ClickLens.AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(ClickLens.AppInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(ClickLens.AppInfo.Version)]
[assembly: ComVisible(false)]

namespace ClickLens
{
    /// <summary>
    /// ★ 배포 전에 여기만 바꾸면 됩니다 ★
    /// </summary>
    internal static class AppInfo
    {
        /// <summary>프로그램 이름 (창 제목, 트레이, 저장 폴더 이름 등에 사용)</summary>
        public const string Name = "ClickLens";

        /// <summary>현재 버전. 새 버전을 낼 때마다 올려주세요. (예: 1.0.0 → 1.0.1)</summary>
        public const string Version = "1.1.1";

        /// <summary>만든 사람 (정보 화면에 표시)</summary>
        public const string Author = "bONg";

        /// <summary>내 블로그 주소 (트레이 메뉴 '블로그 방문', 정보 화면에 사용)</summary>
        public const string BlogUrl = "https://blog.naver.com/10hsb04";
        public const string BlogDisplay = "blog.naver.com/10hsb04";
        public const string PostUrl = "https://blog.naver.com/10hsb04/224535565643";
        public const string GitHubUrl = "https://github.com/87bong/ClickLens";

        /// <summary>
        /// 최신 버전 정보(version.json) 주소.
        /// GitHub 저장소에 version.json 을 올린 뒤, 파일의 "Raw" 주소를 넣으세요.
        /// 예: https://raw.githubusercontent.com/아이디/ClickLens/main/version.json
        /// </summary>
        public const string UpdateJsonUrl = "https://raw.githubusercontent.com/87bong/ClickLens/main/version.json";

        public static bool UpdateConfigured
        {
            get { return !UpdateJsonUrl.Contains("YOUR_GITHUB_ID"); }
        }
    }
}
