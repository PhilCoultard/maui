using System.Drawing;
using System.Text.Json;
using System.Xml.Linq;
using System.Xml.XPath;
using ImageMagick;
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
	[TestCase("Wincore", "mouse", true, 300, 250)]
	[TestCase("Wincore", "mouse", false, 300, 250)]
	[TestCase("Windows", "touch", true, 300, 250)]
	[TestCase("Windows", "touch", false, 300, 250)]
	public void CoordinateTapUsesInputAndOriginSupportedByTheDriver(string automationName, string pointerType,
		bool fromElement, int expectedX, int expectedY)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);

		if (fromElement)
			app.TapElementCoordinates(300, 250);
		else
			app.TapCoordinates(300, 250);

		var sequence = driver.Actions[0];
		Assert.That(sequence.GetProperty("parameters").GetProperty("pointerType").GetString(), Is.EqualTo(pointerType));
		var actions = sequence.GetProperty("actions");
		Assert.That(actions.EnumerateArray().Select(action => action.GetProperty("type").GetString()),
			Is.EqualTo(new[] { "pointerMove", "pointerDown", "pointerUp" }));
		Assert.That(actions[0].GetProperty("origin").GetString(), Is.EqualTo("viewport"));
		Assert.That(actions[0].GetProperty("x").GetInt32(), Is.EqualTo(expectedX));
		Assert.That(actions[0].GetProperty("y").GetInt32(), Is.EqualTo(expectedY));
	}

	[Test]
	public void TapElementUsesViewportBoundsInAnOffsetWinCoreWindow()
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver
		{
			NativeHit = true,
			WindowBounds = new(448, 172, 1024, 736),
			FixedElementBounds = new(20, 30, 200, 80),
		};
		using var app = new AppiumWindowsApp(driver, config);

		app.TapElement("target");

		var move = driver.Actions[0].GetProperty("actions")[0];
		Assert.That(move.GetProperty("origin").GetString(), Is.EqualTo("viewport"));
		Assert.That((move.GetProperty("x").GetInt32(), move.GetProperty("y").GetInt32()), Is.EqualTo((120, 70)));
	}

	[Test]
	public void FailedWinCoreClickFallsBackToViewportCoordinates()
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver
		{
			NativeHit = true,
			ClickFails = true,
			WindowBounds = new(448, 172, 1024, 736),
			FixedElementBounds = new(20, 30, 200, 80),
		};
		using var app = new AppiumWindowsApp(driver, config);

		var result = new AppiumTouchActions(app).Execute("tap", new Dictionary<string, object>
		{
			["element"] = new AppiumElement(driver, "target"),
		});

		Assert.That(result.Result, Is.EqualTo(CommandResponseResult.Success));
		Assert.That(driver.Clicks, Is.EqualTo(1));
		var move = driver.Actions[0].GetProperty("actions")[0];
		Assert.That(move.GetProperty("origin").GetString(), Is.EqualTo("viewport"));
		Assert.That((move.GetProperty("x").GetInt32(), move.GetProperty("y").GetInt32()), Is.EqualTo((120, 70)));
	}

	[TestCase("Wincore", 456, 250)]
	[TestCase("Windows", 456, 250)]
	public void SearchBarClearTapUsesElementCoordinates(string automationName, int expectedX, int expectedY)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver { NativeHit = true, FixedElementBounds = new(300, 230, 240, 40) };
		using var app = new AppiumWindowsApp(driver, config);

		app.TapSearchBarClearButton("searchbar");

		var move = driver.Actions[0].GetProperty("actions")[0];
		Assert.That(move.GetProperty("origin").GetString(), Is.EqualTo("viewport"));
		Assert.That(move.GetProperty("x").GetInt32(), Is.EqualTo(expectedX));
		Assert.That(move.GetProperty("y").GetInt32(), Is.EqualTo(expectedY));
	}

	[TestCase("Wincore", false, 300, 250, 350, 290)]
	[TestCase("Wincore", true, 10, 500, 10, 200)]
	[TestCase("Windows", false, 300, 250, 350, 290)]
	[TestCase("Windows", true, 10, 500, 10, 200)]
	public void CoordinateDragUsesTheDriversViewportOrigin(string automationName, bool viewportRelative,
		int expectedFromX, int expectedFromY, int expectedToX, int expectedToY)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);

		if (viewportRelative)
			app.DragViewportCoordinates(10, 500, 10, 200);
		else
			app.DragCoordinates(300, 250, 350, 290);

		var actions = driver.Actions[0].GetProperty("actions");
		Assert.That(actions.EnumerateArray().Select(action => action.GetProperty("type").GetString()),
			Is.EqualTo(new[] { "pointerMove", "pointerDown", "pointerMove", "pointerUp" }));
		Assert.That(actions[0].GetProperty("origin").GetString(), Is.EqualTo("viewport"));
		Assert.That(actions[0].GetProperty("x").GetInt32(), Is.EqualTo(expectedFromX));
		Assert.That(actions[0].GetProperty("y").GetInt32(), Is.EqualTo(expectedFromY));
		Assert.That(actions[2].GetProperty("origin").GetString(), Is.EqualTo("viewport"));
		Assert.That(actions[2].GetProperty("x").GetInt32(), Is.EqualTo(expectedToX));
		Assert.That(actions[2].GetProperty("y").GetInt32(), Is.EqualTo(expectedToY));
	}

	[TestCase("scrollDown", 0, 120, ScrollStrategy.Auto, 0.6)]
	[TestCase("scrollUp", 0, -120, ScrollStrategy.Auto, 0.6)]
	[TestCase("scrollRight", 120, 0, ScrollStrategy.Auto, 0.6)]
	[TestCase("scrollLeft", -120, 0, ScrollStrategy.Auto, 0.6)]
	[TestCase("scrollDown", 0, 120, ScrollStrategy.Gesture, 1.0)]
	[TestCase("scrollUp", 0, -120, ScrollStrategy.Gesture, 0.6)]
	[TestCase("scrollRight", 120, 0, ScrollStrategy.Gesture, 1.0)]
	[TestCase("scrollLeft", -120, 0, ScrollStrategy.Gesture, 0.6)]
	public void WinCoreScrollUsesWheelOverTheTarget(string command, int deltaX, int deltaY, ScrollStrategy strategy, double percentage)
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
			["swipePercentage"] = percentage,
			["swipeSpeed"] = 500,
			["withInertia"] = true,
		});

		Assert.That(result.Result, Is.EqualTo(CommandResponseResult.Success));
		var sequence = driver.Actions[0];
		Assert.That(sequence.GetProperty("type").GetString(), Is.EqualTo("wheel"));
		var scroll = sequence.GetProperty("actions")[0];
		Assert.That(scroll.GetProperty("origin").GetProperty("element-6066-11e4-a52e-4f735466cecf").GetString(), Is.EqualTo("target"));
		Assert.That(scroll.GetProperty("x").GetInt32(), Is.Zero);
		Assert.That(scroll.GetProperty("y").GetInt32(), Is.Zero);
		Assert.That(scroll.GetProperty("deltaX").GetInt32(), Is.EqualTo(deltaX));
		Assert.That(scroll.GetProperty("deltaY").GetInt32(), Is.EqualTo(deltaY));
	}

	[TestCase("swipeLeftToRight", -18, 30)]
	[TestCase("swipeRightToLeft", 12, -30)]
	public void WinCoreSwipeStartsAtTheTargetAndMovesWithThePointer(string command, int startX, int displacement)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);

		var result = new AppiumSwipeActions(app).Execute(command, new Dictionary<string, object>
		{
			["element"] = new AppiumElement(driver, "target"),
			["swipePercentage"] = 0.8,
			["swipeSpeed"] = 500,
			["withInertia"] = true,
		});

		Assert.That(result.Result, Is.EqualTo(CommandResponseResult.Success));
		var sequence = driver.Actions[0];
		Assert.That(sequence.GetProperty("parameters").GetProperty("pointerType").GetString(), Is.EqualTo("mouse"));
		var actions = sequence.GetProperty("actions");
		Assert.That(actions.EnumerateArray().Select(action => action.GetProperty("type").GetString()),
			Is.EqualTo(new[] { "pointerMove", "pointerDown", "pointerMove", "pointerUp" }));
		Assert.That(actions[0].GetProperty("origin").GetProperty("element-6066-11e4-a52e-4f735466cecf").GetString(), Is.EqualTo("target"));
		Assert.That(actions[0].GetProperty("x").GetInt32(), Is.EqualTo(startX));
		Assert.That(actions[2].GetProperty("origin").GetString(), Is.EqualTo("pointer"));
		Assert.That(actions[2].GetProperty("x").GetInt32(), Is.EqualTo(displacement));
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

	[TestCase("Wincore", "AutoSuggestBox", 1, "editor0")]
	[TestCase("Wincore", "AutoSuggestBox", 2, null)]
	[TestCase("Wincore", "TextBox", 1, "target")]
	[TestCase("Windows", "AutoSuggestBox", 1, "target")]
	public void SendKeysFocusesTheWinCoreSearchEditor(string automationName, string elementClass, int editorCount, string expectedTarget)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver { ElementClass = elementClass, EditorCount = editorCount };
		using var app = new RecordingApp(driver, config);
		var actions = new AppiumTextActions(app);
		var parameters = new Dictionary<string, object>
		{
			["element"] = new AppiumElement(driver, "target"),
			["text"] = "SearchText",
		};

		if (expectedTarget is null)
		{
			Assert.That(() => actions.Execute("sendKeys", parameters), Throws.TypeOf<InvalidOperationException>());
			Assert.That(driver.KeyInputs, Is.Empty);
		}
		else
		{
			Assert.That(actions.Execute("sendKeys", parameters).Result, Is.EqualTo(CommandResponseResult.Success));
			Assert.That(driver.KeyInputs, Is.EqualTo(new[] { (expectedTarget, "SearchText") }));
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

	[TestCase("Wincore", false, "status", "//*[@AutomationId='status' and @IsControlElement='true']", 1)]
	[TestCase("Wincore", false, "user's label", "//*[@AutomationId=concat('user', \"'\", 's label') and @IsControlElement='true']", 1)]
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

	[Test]
	public void WinCoreAccessibilityFallbackDoesNotReturnRawOnlyElements()
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", "Wincore");
		using var driver = new RecordingWindowsDriver
		{
			XPathTree = XDocument.Parse("""
				<Window><Pane AutomationId="optedOut" IsControlElement="false" /></Window>
				"""),
		};
		using var app = new RecordingApp(driver, config);

		Assert.That(AppiumQuery.ByAccessibilityId("optedOut").FindElements(app), Is.Empty);
		Assert.That(driver.Queries.Select(query => query.Using), Is.EqualTo(new[] { "accessibility id", "xpath" }));
	}

	[TestCase("Wincore", "false", "FlyoutPresenter")]
	[TestCase("Wincore", "False", "FlyoutPresenter")]
	[TestCase("Wincore", "false", "Flyout")]
	[TestCase("Wincore", "False", "Flyout")]
	[TestCase("Windows", "False", "Flyout")]
	public void WindowsAlertLookupFindsOnlyTheActiveAlertAndActionSheet(string automationName, string visible, string flyoutClass)
	{
		var config = new Config();
		config.SetProperty("TestDevice", TestDevice.Windows);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver
		{
			XPathTree = XDocument.Parse(automationName == "Wincore" ? $$"""
				<Window>
					<Pane ClassName="ContentDialog" IsOffscreen="true" AutomationId="inactive-alert" />
					<Pane ClassName="ContentDialog" IsOffscreen="True" AutomationId="inactive-alert-uppercase" />
					<Pane ClassName="ContentDialog" IsOffscreen="{{visible}}" AutomationId="active-alert" />
					<Window ClassName="Popup" IsOffscreen="{{visible}}" AutomationId="empty-popup" />
					<Window ClassName="Popup" IsOffscreen="True" AutomationId="inactive-popup">
						<Pane AutomationId="ContentScrollViewer" />
						<Button AutomationId="SecondaryButton" />
					</Window>
					<Window ClassName="Popup" IsOffscreen="{{visible}}" AutomationId="active-popup">
						<Pane AutomationId="ContentScrollViewer" />
						<Button AutomationId="SecondaryButton" />
					</Window>
					<Pane ClassName="{{flyoutClass}}" IsOffscreen="{{visible}}" AutomationId="ordinary-flyout" />
					<Pane ClassName="{{flyoutClass}}" IsOffscreen="True" AutomationId="inactive-sheet">
						<Text AutomationId="ActionSheetTitle" />
					</Pane>
					<Window ClassName="Popup" IsOffscreen="True" AutomationId="sheet-popup">
						<Pane ClassName="{{flyoutClass}}" IsOffscreen="{{visible}}" AutomationId="active-sheet">
							<Text AutomationId="ActionSheetTitle" />
						</Pane>
					</Window>
				</Window>
				""" : """
				<Window>
					<Window ClassName="Popup" IsModal="False" AutomationId="ordinary-flyout" />
					<Window ClassName="Popup" IsModal="True" AutomationId="active-alert" />
					<Window ClassName="Popup" IsModal="True" AutomationId="active-sheet" />
				</Window>
				"""),
		};
		using var app = new AppiumWindowsApp(driver, config);

		var expected = automationName == "Wincore"
			? new[] { "active-alert", "active-popup", "active-sheet" }
			: new[] { "active-alert", "active-sheet" };
		Assert.That(app.GetAlerts(), Has.Count.EqualTo(expected.Length));
		Assert.That(driver.XPathMatches, Is.EqualTo(expected));
	}

	[TestCase(TestDevice.Windows, "Windows")]
	[TestCase(TestDevice.Android, "Wincore")]
	public void OtherDriversKeepTheirOriginalScreenshotBytes(TestDevice device, string automationName)
	{
		var config = new Config();
		config.SetProperty("TestDevice", device);
		config.SetProperty("AutomationName", automationName);
		using var driver = new RecordingWindowsDriver();
		using var app = new RecordingApp(driver, config);
		var path = Path.GetTempFileName();

		try
		{
			Assert.That(app.Screenshot(), Is.EqualTo(driver.ScreenshotBytes));
			app.Screenshot(path);
			Assert.That(File.ReadAllBytes(path), Is.EqualTo(driver.ScreenshotBytes));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Test]
	public void WinCoreScreenshotUsesTheDriversCaptureOrigin()
	{
		using var image = new MagickImage(MagickColors.White, 1024, 768);
		using var driver = new RecordingWindowsDriver { ScreenshotBytes = image.ToByteArray(MagickFormat.Png) };

		var screenshot = WindowsScreenshot.Capture(driver, _ => new Rectangle(207, 100, 1010, 761));

		using var actual = new MagickImage(screenshot);
		Assert.That((actual.Width, actual.Height), Is.EqualTo((1010u, 761u)));
	}

	[TestCase(1, 0, 0)]
	[TestCase(0, 1, 0)]
	[TestCase(0, 0, 1)]
	public void WinCoreScreenshotRejectsMovingOrResizingWindows(int move, int resize, int frameChange)
	{
		using var image = new MagickImage(MagickColors.White, 1024, 768);
		using var driver = new RecordingWindowsDriver { ScreenshotBytes = image.ToByteArray(MagickFormat.Png) };
		bool captured = false;
		driver.ScreenshotTaken = () =>
		{
			captured = true;
			driver.WindowBounds = new Rectangle(200 + move, 100, 1024 + resize, 768);
		};

		Assert.Throws<InvalidOperationException>(() => WindowsScreenshot.Capture(driver,
			_ => new Rectangle(207, 100, 1010 - (captured ? frameChange : 0), 761)));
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
		public bool ClickFails { get; init; }
		public int EditorCount { get; init; }
		public string ElementClass { get; init; }
		public XDocument XPathTree { get; init; }
		public string[] XPathMatches { get; private set; }
		public Rectangle? FixedElementBounds { get; init; }
		public List<(string Using, string Value)> Queries { get; } = new();
		public List<string> ClearedElements { get; } = new();
		public List<(string Element, string Text)> KeyInputs { get; } = new();
		public JsonElement Actions { get; private set; }
		public byte[] ScreenshotBytes { get; init; } = [1, 2, 3];
		public Rectangle WindowBounds { get; set; } = new(200, 100, 1024, 768);
		public Action ScreenshotTaken { get; set; }

		protected override Task<Response> ExecuteAsync(string driverCommandToExecute, Dictionary<string, object> parameters) =>
			Task.FromResult(Execute(driverCommandToExecute, parameters));

		protected override Response Execute(string driverCommandToExecute, Dictionary<string, object> parameters)
		{
			object value = null;
			if (driverCommandToExecute == DriverCommand.NewSession)
				value = new Dictionary<string, object> { ["platformName"] = "Windows" };
			else if (driverCommandToExecute == DriverCommand.GetWindowRect)
				value = new Dictionary<string, object>
				{
					["x"] = (long)WindowBounds.X,
					["y"] = (long)WindowBounds.Y,
					["width"] = (long)WindowBounds.Width,
					["height"] = (long)WindowBounds.Height
				};
			else if (driverCommandToExecute == DriverCommand.GetCurrentWindowHandle)
				value = "0x0000abcd";
			else if (driverCommandToExecute == DriverCommand.GetElementRect)
			{
				RectReads++;
				var rect = FixedElementBounds ?? new Rectangle(RectReads == 1 ? 200 : 20, 30, 40, 20);
				value = new Dictionary<string, object> { ["x"] = (long)rect.X, ["y"] = (long)rect.Y, ["width"] = (long)rect.Width, ["height"] = (long)rect.Height };
			}
			else if (driverCommandToExecute == DriverCommand.ClickElement)
			{
				Clicks++;
				if (ClickFails)
					throw new ElementNotInteractableException("The element does not support an accessibility click.");
			}
			else if (driverCommandToExecute == DriverCommand.Actions)
				Actions = JsonSerializer.SerializeToElement(parameters["actions"]);
			else if (driverCommandToExecute == DriverCommand.Screenshot)
			{
				value = Convert.ToBase64String(ScreenshotBytes);
				ScreenshotTaken?.Invoke();
			}
			else if (driverCommandToExecute == DriverCommand.ClearElement)
			{
				var id = (string)parameters["id"];
				ClearedElements.Add(id);
				if (id == "target")
					throw new UnknownErrorException("PatternNotSupported: Element does not support ValuePattern.");
			}
			else if (driverCommandToExecute == DriverCommand.GetElementAttribute)
			{
				Assert.That(parameters["name"], Is.EqualTo("ClassName"));
				value = ElementClass;
			}
			else if (driverCommandToExecute == DriverCommand.SendKeysToElement)
				KeyInputs.Add(((string)parameters["id"], (string)parameters["text"]));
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
				var selector = (string)parameters["value"];
				Queries.Add((strategy, selector));
				if (strategy == "xpath" && XPathTree is not null)
				{
					XPathMatches = XPathTree.XPathSelectElements(selector).Select(element => (string)element.Attribute("AutomationId")).ToArray();
					value = XPathMatches.Select(id => new Dictionary<string, object> { ["element-6066-11e4-a52e-4f735466cecf"] = id }).ToArray();
				}
				else
				{
					value = strategy == "xpath" || NativeHit
						? new object[] { new Dictionary<string, object> { ["element-6066-11e4-a52e-4f735466cecf"] = "target" } }
						: Array.Empty<object>();
				}
			}
			else if (driverCommandToExecute != DriverCommand.Quit)
				throw new InvalidOperationException($"Unexpected driver command: {driverCommandToExecute}");

			return new Response("recording", value, WebDriverResult.Success);
		}
	}
}
