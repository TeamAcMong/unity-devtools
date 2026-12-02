using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using DreamTech.DevTools.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace DreamTech.DevTools.Tests
{
	/// <summary>
	/// The result sheet: a status report run from the panel must be readable whole, not a 110-character toast. Needs a
	/// graphics device (unity-run.py ... --graphics).
	/// </summary>
	[Category("DevTools.UI")]
	public sealed class HudResultTests
	{
		const string Category = "Result test";
		static readonly string LongToken = new string('x', 3200); // a one-line JSON body: no spaces to wrap at

		sealed class ReportModule : IDevModule
		{
			public void Register(DevRegistry registry)
			{
				registry.Action(Category, "Report", () => DevResult.Success(Report()));
				registry.Action(Category, "Short", () => DevResult.Success("done"));
			}
		}

		static string Report()
		{
			var sb = new StringBuilder();
			for (int i = 1; i <= 40; i++) sb.Append("line ").Append(i).Append(": queue ").Append(i * 3).Append('\n');
			sb.Append('\n').Append("last body ").Append(LongToken).Append('\n').Append("END OF REPORT");
			return sb.ToString();
		}

		readonly object _owner = new object();
		GameObject _eventSystem;

		[UnitySetUp]
		public IEnumerator SetUp()
		{
			if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("the HUD panel needs a graphics device: run tools/unity-run.py test playmode --graphics");
			DevToolsHost.Ensure();
			if (EventSystem.current == null) _eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
			DevTools.Registry.RegisterModule(new ReportModule(), _owner);
			DevToolsHud.SetHidden(false);
			Assert.IsTrue(DevToolsHud.ShowTab(Category));
			for (int i = 0; i < 12; i++) yield return null;
		}

		[TearDown]
		public void TearDown()
		{
			DevToolsHud.SetHidden(true); // also closes the sheet
			DevToolsHud.SetHidden(false);
			DevToolsHud.Open(false);
			DevTools.Registry.Remove(_owner);
			if (_eventSystem != null) Object.Destroy(_eventSystem);
		}

		static VisualElement Root() => Object.FindFirstObjectByType<UIDocument>().rootVisualElement;

		static VisualElement Sheet() => Root().Q("dt-result");

		/// <summary>The Run button of the command card titled <paramref name="label"/>.</summary>
		static Button PanelButton(string label)
		{
			var card = Root().Q("dt-panel").Query(className: "dt-card").ToList().FirstOrDefault(c => c.Q<Label>(className: "dt-card__label")?.text == label);
			return card?.Q(className: "dt-card__actions").Query<Button>().ToList().LastOrDefault();
		}

		static void Tap(VisualElement element)
		{
			Vector2 at = element.worldBound.center;
			foreach (var type in new[] { typeof(PointerDownEvent), typeof(PointerUpEvent) })
			{
				var method = typeof(HudResultTests).GetMethod(nameof(Send), BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(type);
				method.Invoke(null, new object[] { element, at });
			}
		}

		static void Send<T>(VisualElement element, Vector2 panelPosition) where T : PointerEventBase<T>, new()
		{
			var e = PointerEventBase<T>.GetPooled();
			void Set(string property, object value)
			{
				var p = typeof(PointerEventBase<T>).GetProperty(property, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				p?.GetSetMethod(true)?.Invoke(e, new[] { value });
			}
			Set("pointerId", 1);
			Set("pointerType", "touch");
			Set("isPrimary", true);
			Set("position", (Vector3)panelPosition);
			Set("localPosition", (Vector3)element.WorldToLocal(panelPosition));
			Set("button", 0);
			Set("pressedButtons", typeof(T) == typeof(PointerUpEvent) ? 0 : 1);
			e.target = element;
			element.SendEvent(e);
			e.Dispose();
		}

		[UnityTest]
		public IEnumerator ALongAnswerOpensTheSheetWithEveryLine()
		{
			var report = PanelButton("Report");
			Assert.IsNotNull(report, "the Report command button");
			Tap(report);
			for (int i = 0; i < 4; i++) yield return null;

			Assert.IsTrue(DevToolsHud.IsResultOpen, "a multi-line answer tapped in the panel opens the sheet");
			var texts = Sheet().Query<Label>(className: "dt-result__text").ToList();
			string shown = string.Concat(texts.Select(t => t.text));
			StringAssert.Contains("line 1:", shown);
			StringAssert.Contains("line 40:", shown);
			StringAssert.Contains("END OF REPORT", shown);
			Assert.AreEqual(Report().Replace("\n", ""), shown, "nothing of the answer is cut");
			Assert.IsTrue(texts.All(t => t.text.Length <= 1500), "long lines are split so no label runs past the text mesh limit");

			var toast = Root().Q<Label>("dt-toast");
			StringAssert.Contains("tap to read all", toast.text, "the toast says the rest is in the sheet");

			var sheetBox = Sheet().worldBound;
			Assert.Greater(sheetBox.height, 200f, "the sheet has room to read");
			Assert.IsTrue(DevToolsHud.IsPointerOverHud(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)), "the sheet blocks taps to the game");

			Tap(Sheet().Q<Button>(className: "dt-btn--icon"));
			yield return null;
			Assert.IsFalse(DevToolsHud.IsResultOpen, "the close button closes it");

			Tap(toast);
			yield return null;
			Assert.IsTrue(DevToolsHud.IsResultOpen, "a tap on the toast opens it again");
		}

		[UnityTest]
		public IEnumerator AShortAnswerStaysInTheToast()
		{
			Tap(PanelButton("Short"));
			for (int i = 0; i < 4; i++) yield return null;
			Assert.IsFalse(DevToolsHud.IsResultOpen, "a one-line answer needs no sheet");
			Assert.AreEqual("done", Root().Q<Label>("dt-toast").text);
		}

		[UnityTest]
		public IEnumerator TheHudCommandReopensTheLastLongAnswer()
		{
			DevTools.Execute("result-test.report");
			yield return null;
			Assert.IsFalse(DevToolsHud.IsResultOpen, "a console / script run does not pop the sheet over the game");
			Assert.AreEqual("result sheet open", DevTools.Execute("hud.show-last-result"));
			yield return null;
			Assert.IsTrue(DevToolsHud.IsResultOpen);
		}
	}
}
