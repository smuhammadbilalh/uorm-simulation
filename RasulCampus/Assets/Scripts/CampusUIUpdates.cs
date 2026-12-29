using UnityEngine;
using UnityEngine.UIElements;

/// The bar for an optional update, the page for a required one, and the update row in Settings.
public partial class CampusUI
{
    VisualElement updateBar, updatePage, updateBarFill, updatePageFill; Label barTitle, barWords, mustTitle, mustWords; Button barGo, mustGo, mustOffline; UICard updateCard; Button cardGo; string updateShown; bool updateBegun;
    bool MustUpdate => updatePage != null && updatePage.style.display == DisplayStyle.Flex;

    void BuildUpdates()
    {
        updateShown = null; updateCard = null;
        updateBar = Ui.Box(root, "update-bar", true); updateBar.Add(new UIIcon("info", 20)); var w = Ui.Box(updateBar, "point-words"); barTitle = Ui.Text(w, "", "strong"); barWords = Ui.Text(w, "", "cap t2 wrap");
        updateBarFill = Ui.Box(Ui.Box(w, "load-track"), "load-bar"); barGo = Ui.Btn(updateBar, "Update", "btn acc", StoreUpdates.Install); Ui.Btn(updateBar, "Later", "btn final", StoreUpdates.Dismiss); Ui.Show(updateBar, false);

        updatePage = Ui.Box(root, "fill smoke", true); var box = Ui.Box(updatePage, "dialog shown", true); var words = Ui.Box(box, "dialog-words update-words"); CrestPicture(words, 96);
        mustTitle = Ui.Text(words, "", "tt strong wrap"); mustWords = Ui.Text(words, "", "wrap dialog-text"); updatePageFill = Ui.Box(Ui.Box(words, "load-track"), "load-bar");
        var row = Ui.Box(box, "dialog-buttons"); mustGo = Ui.Btn(row, "Update", "btn acc", StoreUpdates.Install); Ui.Btn(row, "Store page", "btn", StoreUpdates.OpenStore); Ui.Btn(row, "Quit", "btn final", Application.Quit);
        mustOffline = Ui.Btn(words, "You are offline: use the app for now", "btn update-offline", StoreUpdates.ContinueOffline); Ui.Show(updatePage, false);
    }
    void StepUpdates()
    {
        if (!updateBegun && !testing && introAt < 0 && loadAt < 0 && page == Page.Home) 
        {
            updateBegun = true;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            StoreUpdates.Begin(Own());
#endif
        }
        StoreUpdates.Step(); bool must = StoreUpdates.Blocking && introAt < 0 && loadAt < 0, bar = StoreUpdates.ShowBar && !must && !SetupOpen && !photo && page is Page.Home or Page.Pause && StoreUpdates.ShowBar && !SetupOpen;
        if (must && !MustUpdate) { CloseFlyout(); CloseDialog(); if (photo) LeavePhoto(); if (page == Page.None) Open(Page.Pause); last = mustGo; }
        Ui.Show(updatePage, must); Ui.Show(updateBar, bar); if (must) Ui.Show(mustOffline, !StoreUpdates.Online);
        string now = $"{StoreUpdates.Now} {StoreUpdates.Title} {StoreUpdates.Progress:0.00} {must} {bar} {page}"; if (now == updateShown) return; updateShown = now;

        string go = StoreUpdates.Now switch { StoreUpdates.Stage.Ready => "Install now", StoreUpdates.Stage.Failed or StoreUpdates.Stage.CheckFailed => "Try again", _ => "Update" }; bool loadingNow = StoreUpdates.Now is StoreUpdates.Stage.Downloading or StoreUpdates.Stage.Installing; var wide = Length.Percent(StoreUpdates.Progress * 100);
        barTitle.text = mustTitle.text = StoreUpdates.Title; barWords.text = mustWords.text = StoreUpdates.Words; barGo.text = mustGo.text = go; Ui.Show(barGo, !loadingNow); mustGo.SetEnabled(!StoreUpdates.Busy);
        updateBarFill.style.width = updatePageFill.style.width = wide; Ui.Show(updateBarFill.parent, loadingNow); Ui.Show(updatePageFill.parent, loadingNow);
        if (updateCard == null) return;
        updateCard.Note = $"Version {Application.version}. {(StoreUpdates.Title == "" ? "" : StoreUpdates.Title + ". ")}{StoreUpdates.Words}"; cardGo.text = StoreUpdates.Now is StoreUpdates.Stage.Available or StoreUpdates.Stage.Ready or StoreUpdates.Stage.Failed ? go : "Check for updates"; cardGo.SetEnabled(!StoreUpdates.Busy && StoreUpdates.Now != StoreUpdates.Stage.Unsupported);
    }
    void FillUpdates(VisualElement page)
    {
        updateCard = new UICard("info", "App updates", "Version"); page.Add(updateCard); updateShown = null;
        cardGo = Ui.Btn(updateCard.side, "Check for updates", "btn final", () => { if (StoreUpdates.Now is StoreUpdates.Stage.Available or StoreUpdates.Stage.Ready or StoreUpdates.Stage.Failed) StoreUpdates.Install(); else StoreUpdates.Check(); });
    }
}
