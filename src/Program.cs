using System;
using System.Windows.Forms;

namespace SkyrimCheatMenu
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--self-test", StringComparison.OrdinalIgnoreCase))
                {
                    return RunSelfTest();
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(true));
            return 0;
        }

        private static int RunSelfTest()
        {
            try
            {
                SkyrimMemory.VerifyOffsets();
                MainThreadHook.SelfTestStub();
                if (SkyrimData.Items.Count != 26)
                {
                    throw new InvalidOperationException("Expected 26 Skyrim items.");
                }
                if (SkyrimData.Skills.Count != 18)
                {
                    throw new InvalidOperationException("Expected 18 Skyrim skills.");
                }
                if (SkyrimData.ExtraActorValues.Count < 6)
                {
                    throw new InvalidOperationException("Expected extra actor values.");
                }

                using (MainForm form = new MainForm(false))
                {
                    if (form.Width < 800 || form.Height < 550)
                    {
                        throw new InvalidOperationException("Unexpected form dimensions.");
                    }
                }

                ItemStatsSnapshot snap = new ItemStatsSnapshot();
                snap.Name = "Test";
                snap.FormType = SkyrimMemory.FORMTYPE_WEAP;
                if (snap.FormType != 0x29)
                {
                    throw new InvalidOperationException("Unexpected WEAP type.");
                }

                Console.WriteLine(string.Format(
                    "SELF-TEST PASS: DirectMemory=x64, HookStub=OK, ItemEditor=OK, Items={0}, Skills={1}, ExtraAV={2}, GameSettings={3}",
                    SkyrimData.Items.Count,
                    SkyrimData.Skills.Count,
                    SkyrimData.ExtraActorValues.Count,
                    SkyrimData.GameSettings.Count));
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("SELF-TEST FAIL: " + ex.Message);
                return 1;
            }
        }
    }
}
