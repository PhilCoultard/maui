using System.Text.Json;
using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Windows;
using OpenQA.Selenium.Remote;
using UITest.Appium;
using UITest.Core;

namespace UITest.NUnit.Tests;

public class WindowsTouchActionsTests
{
	[TestCase("Wincore", "mouse")]
	[TestCase("Windows", "touch")]
	public void CoordinateTapUsesInputSupportedByTheDriver(string automationName, string pointerType)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);

		var result = new AppiumTouchActions(app).Execute("tapCoordinates", new Dictionary<string, object>
		{
			["x"] = 20,
			["y"] = 30,
		});

		Assert.That(result.Result, Is.EqualTo(CommandResponseResult.Success));
		var sequence = driver.Actions[0];
		Assert.That(sequence.GetProperty("parameters").GetProperty("pointerType").GetString(), Is.EqualTo(pointerType));
		Assert.That(sequence.GetProperty("actions").EnumerateArray().Select(action => action.GetProperty("type").GetString()),
			Is.EqualTo(new[] { "pointerMove", "pointerDown", "pointerUp" }));
	}

	[TestCase("scrollDown", 0, 120, 42, ScrollStrategy.Auto)]
	[TestCase("scrollUp", 0, -120, 31, ScrollStrategy.Auto)]
	[TestCase("scrollRight", 120, 0, 40, ScrollStrategy.Auto)]
	[TestCase("scrollLeft", -120, 0, 40, ScrollStrategy.Auto)]
	[TestCase("scrollDown", 0, 120, 42, ScrollStrategy.Gesture)]
	[TestCase("scrollUp", 0, -120, 31, ScrollStrategy.Gesture)]
	[TestCase("scrollRight", 120, 0, 40, ScrollStrategy.Gesture)]
	[TestCase("scrollLeft", -120, 0, 40, ScrollStrategy.Gesture)]
	public void WinCoreScrollUsesWheelOverTheTarget(string command, int deltaX, int deltaY, int originY, ScrollStrategy strategy)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);

		var result = new AppiumScrollActions(app).Execute(command, new Dictionary<string, object>
		{
			["element"] = new AppiumElement(driver, "target"),
			["strategy"] = strategy,
			["swipePercentage"] = 0.6,
			["swipeSpeed"] = 500,
			["withInertia"] = true,
		});

		Assert.That(result.Result, Is.EqualTo(CommandResponseResult.Success));
		var sequence = driver.Actions[0];
		Assert.That(sequence.GetProperty("type").GetString(), Is.EqualTo("wheel"));
		var scroll = sequence.GetProperty("actions")[0];
		Assert.That(scroll.GetProperty("origin").GetString(), Is.EqualTo("viewport"));
		Assert.That(scroll.GetProperty("y").GetInt32(), Is.EqualTo(originY));
		Assert.That(scroll.GetProperty("deltaX").GetInt32(), Is.EqualTo(deltaX));
		Assert.That(scroll.GetProperty("deltaY").GetInt32(), Is.EqualTo(deltaY));
	}

	[TestCase("pinchToZoomIn")]
	[TestCase("pinchToZoomInCoordinates")]
	[TestCase("pinchToZoomOut")]
	[TestCase("pinchToZoomOutCoordinates")]
	public void WinCoreRejectsUnsupportedPinchBeforeSendingInput(string command)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);

		Assert.Throws<NotSupportedException>(() => app.CommandExecutor.Execute(command, new Dictionary<string, object>
		{
			["element"] = new AppiumElement(driver, "target"),
			["x"] = 20,
			["y"] = 30,
			["duration"] = TimeSpan.FromSeconds(1),
		}));
		Assert.That(driver.Actions.ValueKind, Is.EqualTo(JsonValueKind.Undefined));
	}

	[Test]
	public void WinCoreContextMenuUsesRightClickRatherThanLongPress()
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);

		var result = new AppiumWindowsContextMenuActions(app).Execute("activateContextMenu", new Dictionary<string, object>
		{
			["element"] = new AppiumElement(driver, "target"),
		});

		Assert.That(result.Result, Is.EqualTo(CommandResponseResult.Success));
		var sequence = driver.Actions[0];
		Assert.That(sequence.GetProperty("parameters").GetProperty("pointerType").GetString(), Is.EqualTo("mouse"));
		Assert.That(sequence.GetProperty("actions")[1].GetProperty("button").GetInt32(), Is.EqualTo(2));
	}

	[TestCase(1)]
	[TestCase(2)]
	public void WinCoreClearUsesTheInnerEditorOnlyWhenUnambiguous(int editorCount)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver { EditorCount = editorCount };
		using var app = new RecordingApp(driver, config);
		var actions = new AppiumTextActions(app);
		var parameters = new Dictionary<string, object> { ["element"] = new AppiumElement(driver, "target") };

		if (editorCount == 1)
		{
			Assert.That(actions.Execute("clear", parameters).Result, Is.EqualTo(CommandResponseResult.Success));
			Assert.That(driver.ClearedElements, Is.EqualTo(new[] { "target", "editor0" }));
		}
		else
		{
			Assert.That(() => actions.Execute("clear", parameters), Throws.TypeOf<UnknownErrorException>());
			Assert.That(driver.ClearedElements, Is.EqualTo(new[] { "target" }));
		}
	}

	[TestCase("tap", "Wincore", 5)]
	[TestCase("click", "Wincore", 5)]
	[TestCase("tap", "Windows", 0)]
	[TestCase("click", "Windows", 0)]
	public void ClickAndTapWaitForMovingElementsOnlyOnWinCore(string command, string automationName, int minimumRectReads)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);
		ICommandExecutionGroup actions = command == "tap" ? new AppiumTouchActions(app) : new AppiumMouseActions(app);

		var result = actions.Execute(command, new Dictionary<string, object>
		{
			["element"] = new AppiumElement(driver, "target")
		});

		Assert.That(result.Result, Is.EqualTo(CommandResponseResult.Success));
		Assert.That(driver.RectReads, Is.GreaterThanOrEqualTo(minimumRectReads));
		Assert.That(driver.Clicks, Is.EqualTo(1));
		if (automationName == "Windows")
			Assert.That(driver.RectReads, Is.Zero);
	}

	[TestCase("Wincore", false, "status", "//*[@AutomationId='status']", 1)]
	[TestCase("Wincore", false, "user's label", "//*[@AutomationId=concat('user', \"'\", 's label')]", 1)]
	[TestCase("Wincore", true, "status", null, 1)]
	[TestCase("Windows", false, "status", null, 0)]
	public void AccessibilityLookupFallsBackOnlyForWinCoreMisses(string automationName, bool nativeHit, string id, string xpath, int expectedCount)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver { NativeHit = nativeHit };
		using var app = new RecordingApp(driver, config);

		var found = AppiumQuery.ByAccessibilityId(id).FindElements(app);

		Assert.That(found, Has.Count.EqualTo(expectedCount));
		Assert.That(driver.Queries.Select(query => query.Using), Is.EqualTo(xpath is null
			? new[] { "accessibility id" }
			: new[] { "accessibility id", "xpath" }));
		if (xpath is not null)
			Assert.That(driver.Queries[1].Value, Is.EqualTo(xpath));
	}

	[Test]
	public void SingleAccessibilityLookupAlsoFallsBackOnWinCore()
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);

		var found = AppiumQuery.ByAccessibilityId("status").FindElement(app);

		Assert.That(found, Is.Not.Null);
		Assert.That(driver.Queries.Select(query => query.Using), Is.EqualTo(new[] { "accessibility id", "xpath" }));
	}

	sealed class RecordingApp(AppiumDriver driver, IConfig config) : AppiumApp(driver, config)
	{
		public override ApplicationState AppState => ApplicationState.Running;
	}

	sealed class RecordingWindowsDriver() : WindowsDriver(new Uri("http://127.0.0.1:1"), new AppiumOptions())
	{
		public int RectReads { get; private set; }
		public int Clicks { get; private set; }
		public bool NativeHit { get; set; }
		public int EditorCount { get; init; }
		public List<(string Using, string Value)> Queries { get; } = new();
		public List<string> ClearedElements { get; } = new();
		public JsonElement Actions { get; private set; }

		protected override Task<Response> ExecuteAsync(string driverCommandToExecute, Dictionary<string, object> parameters) =>
			Task.FromResult(Execute(driverCommandToExecute, parameters));

		protected override Response Execute(string driverCommandToExecute, Dictionary<string, object> parameters)
		{
			object value = null;
			if (driverCommandToExecute == DriverCommand.NewSession)
				value = new Dictionary<string, object> { ["platformName"] = "Windows" };
			else if (driverCommandToExecute == DriverCommand.GetElementRect)
			{
				RectReads++;
				value = new Dictionary<string, object> { ["x"] = RectReads == 1 ? 200L : 20L, ["y"] = 30L, ["width"] = 40L, ["height"] = 20L };
			}
			else if (driverCommandToExecute == DriverCommand.ClickElement)
				Clicks++;
			else if (driverCommandToExecute == DriverCommand.Actions)
				Actions = JsonSerializer.SerializeToElement(parameters["actions"]);
			else if (driverCommandToExecute == DriverCommand.ClearElement)
			{
				var id = (string)parameters["id"];
				ClearedElements.Add(id);
				if (id == "target")
					throw new UnknownErrorException("PatternNotSupported: Element does not support ValuePattern.");
			}
			else if (driverCommandToExecute == DriverCommand.FindChildElements)
			{
				Assert.That(parameters["id"], Is.EqualTo("target"));
				Assert.That(parameters["using"], Is.EqualTo("xpath"));
				Assert.That(parameters["value"], Is.EqualTo(".//*[@ClassName='TextBox']"));
				value = Enumerable.Range(0, EditorCount)
					.Select(i => new Dictionary<string, object> { ["element-6066-11e4-a52e-4f735466cecf"] = $"editor{i}" })
					.ToArray();
			}
			else if (driverCommandToExecute == DriverCommand.FindElements)
			{
				var strategy = (string)parameters["using"];
				Queries.Add((strategy, (string)parameters["value"]));
				value = strategy == "xpath" || NativeHit
					? new object[] { new Dictionary<string, object> { ["element-6066-11e4-a52e-4f735466cecf"] = "target" } }
					: Array.Empty<object>();
			}
			else if (driverCommandToExecute != DriverCommand.Quit)
				throw new InvalidOperationException($"Unexpected driver command: {driverCommandToExecute}");

			return new Response("recording", value, WebDriverResult.Success);
		}
	}
}
