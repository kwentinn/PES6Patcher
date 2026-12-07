namespace PES6Patcher;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        LanguagePreference.Apply(LanguagePreference.Load());

        // the match recording runs for the whole run of the patcher, across the window's rebuilds
        if (MatchRecording.LoadEnabled()) MatchRecording.Start();

        // Changing the language rebuilds the window (no restart: that would ask for administrator rights again).
        MainForm.State? state = null;
        do
        {
            ThemePreference.Apply(ThemePreference.Load());
            var form = new MainForm(state);
            Application.Run(form);
            state = form.RebuildWith;
        } while (state != null);

        // a match being recorded is zipped before the patcher quits
        MatchRecording.Stop();
    }
}
