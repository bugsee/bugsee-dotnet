namespace TestApp;
using BugseePlugin;

public partial class MainPage : ContentPage
{
	int count = 0;
	bool isLaunched = false;

	public MainPage()
	{
		InitializeComponent();
	}

	private void OnCounterClicked(object sender, EventArgs e)
	{
		if (isLaunched)
		{
			Bugsee.CreateReport((report) => {
				if (report == null)
				{
					return;
				}

				report.Summary = "Test Report";
				report.Description = "This is a test report";
				report.Severity = BugseeSeverityLevel.Critical;
				report.Labels = new List<string> { "Test", "Report" };
				report.Attributes = new Dictionary<string, object> {
					{ "Test", "Attribute" }
				};
				report.Attachments = new List<IBugseeAttachment> {
					new BugseeAttachment() {
						FileName = "Test.txt",
						DataString = "This is a test attachment"
					}
				};
				
				Bugsee.Upload(report);
			});
		}
		else
		{
			var aOptions = new AndroidLaunchOptions();
			aOptions.DetectAppExit = true;
			aOptions.SetCustomOption("debug", true);
			Bugsee.Launch(() => Platform.CurrentActivity, "116b64a4-a1ec-44e3-bc51-cd93c1570338", aOptions);

			// var iOptions = new IOSLaunchOptions();
			// iOptions.DetectAppExit = true;
			// iOptions.SetCustomOption("debug", true);
			// Bugsee.Launch("1d0716fd-8657-437b-a154-02818178f918", iOptions);

			isLaunched = true;
		}

		count++;

		if (count == 1)
			CounterBtn.Text = $"Clicked {count} time";
		else
			CounterBtn.Text = $"Clicked {count} times";

		SemanticScreenReader.Announce(CounterBtn.Text);
	}
}

