#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace Cards.EditorTools
{
    /// <summary>
    /// Дописать в готовый проект Xcode то, чего Unity туда не кладёт.
    ///
    /// Начиная с iOS 14 Apple не пускает программу в свою же сеть молча: без
    /// объяснения, зачем ей соседи по Wi-Fi, система тихо глушит и рассылку
    /// вопросов, и ответы. Для игры это смерть — гость просто не находит стол
    /// и не понимает почему.
    /// </summary>
    public static class AppleFinish
    {
        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string folder)
        {
            if (target != BuildTarget.iOS) return;

            string path = Path.Combine(folder, "Info.plist");
            if (!File.Exists(path))
            {
                Debug.LogWarning("[Карточки] Не нашёлся Info.plist: " + path);
                return;
            }

            var plist = new PlistDocument();
            plist.ReadFromFile(path);
            PlistElementDict root = plist.root;

            root.SetString("NSLocalNetworkUsageDescription",
                "Чтобы найти стол и играть с теми, кто рядом в той же сети.");

            // Столы ищутся вопросом в свою сеть, а не через интернет: Apple
            // хочет знать, какие именно службы мы спрашиваем.
            PlistElementArray services = root.CreateArray("NSBonjourServices");
            services.AddString("_cards1._udp");
            services.AddString("_cards1._tcp");

            root.SetString("NSCameraUsageDescription",
                "Камера нужна, чтобы читать марку с карточки при оплате.");

            plist.WriteToFile(path);
            Debug.Log("[Карточки] В Info.plist дописано разрешение на местную сеть.");
        }
    }
}
#endif
