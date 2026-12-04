using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class LanguageChangeServiceTests
{
    [TestMethod]
    public void ConfirmSelection_CurrentLanguage_DoesNotSavePreferences()
    {
        void VerifySelection()
        {
            ComboBox selector = new ComboBox();
            string currentCulture = LocalizationManager.Instance.CultureName;
            selector.Items.Add(currentCulture);
            selector.SelectedItem = currentCulture;
            int saveCalls = 0;
            int expectedSaveCalls = 0;

            LanguageChangeService.ConfirmSelection(selector, SaveLanguage)
                .GetAwaiter().GetResult();

            Assert.AreEqual(expectedSaveCalls, saveCalls);

            Task<PreferencesStatus> SaveLanguage(string cultureName)
            {
                _ = cultureName;
                saveCalls++;
                return Task.FromResult(PreferencesStatus.Success);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifySelection);
    }
}
