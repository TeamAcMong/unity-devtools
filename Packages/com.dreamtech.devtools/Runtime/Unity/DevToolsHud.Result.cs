#if UNITY_EDITOR || DEVELOPMENT_BUILD || DREAMTECH_DEVTOOLS
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DreamTech.DevTools.Unity
{
	// The result sheet: the whole answer of a command when it does not fit the one-line toast (a status report, a dump).
	public sealed partial class DevToolsHud
	{
		VisualElement _result;
		DevScrollView _resultBody;
		Label _resultTitle;
		DevLogEntry _resultEntry, _lastLongResult;

		/// <summary>True while the result sheet is on screen.</summary>
		public static bool IsResultOpen => _instance != null && _instance._result != null && _instance._result.resolvedStyle.display != DisplayStyle.None
		                                   && _instance._resultEntry != null;

		/// <summary>An answer the toast cannot show whole: more than one line, or longer than the toast.</summary>
		static bool IsLongResult(string message) => message.IndexOf('\n') >= 0 || message.Length > Tuning.ToastMaxCharacters;

		/// <summary>Toast text of a long answer: its first line, cut so the hint that the sheet holds the rest stays visible.</summary>
		static string ToastForLongResult(string shortened)
		{
			const string Hint = "  · tap to read all";
			int room = Tuning.ToastResultCharacters;
			string first = FirstLineOf(shortened);
			return (first.Length > room ? first.Substring(0, room - 3) + "..." : first) + Hint;
		}

		void ShowResult(DevLogEntry entry)
		{
			if (_root == null || entry == null) return;
			if (_result == null) BuildResult();
			_resultEntry = entry;
			_resultTitle.text = "> " + entry.Line;
			_result.EnableInClassList("dt-result--error", !entry.Ok);
			_resultBody.Clear();
			// one label per line, long lines in chunks: a single huge label runs past the text mesh limit and stops drawing
			foreach (string line in entry.Message.Replace("\r", "").Split('\n'))
			{
				if (line.Length == 0)
				{
					var gap = new VisualElement();
					gap.AddToClassList("dt-result__gap");
					_resultBody.Add(gap);
					continue;
				}
				for (int start = 0; start < line.Length; start += Tuning.ResultChunkCharacters)
				{
					var text = new Label(line.Substring(start, Mathf.Min(Tuning.ResultChunkCharacters, line.Length - start)));
					text.AddToClassList("dt-result__text");
					_resultBody.Add(text);
				}
			}
			_resultBody.scrollOffset = Vector2.zero;
			PlaceResult();
			Show(_result, true);
			_result.BringToFront();
		}

		void CloseResult()
		{
			_resultEntry = null;
			if (_result != null) Show(_result, false);
		}

		void BuildResult()
		{
			_result = new VisualElement { name = "dt-result" };
			_result.AddToClassList("dt-result");

			var header = new VisualElement();
			header.AddToClassList("dt-result__header");
			_resultTitle = new Label();
			_resultTitle.AddToClassList("dt-result__title");
			header.Add(_resultTitle);
			var copy = MakeButton("Copy", "dt-btn--ghost", () =>
			{
				if (_resultEntry == null) return;
				GUIUtility.systemCopyBuffer = _resultEntry.Message;
				ShowToast("copied", true);
			});
			copy.AddToClassList("dt-btn--small");
			copy.AddToClassList("dt-result__copy");
			header.Add(copy);
			var close = MakeButton("", "dt-btn--icon", CloseResult);
			close.Add(new DevIcon(DevIcon.Shape.Close));
			close.tooltip = "Close";
			header.Add(close);
			_result.Add(header);

			_resultBody = new DevScrollView(false) { name = "dt-result-body" };
			_resultBody.AddToClassList("dt-result__body");
			_resultBody.AddManipulator(new DragScrollManipulator(_resultBody));
			_result.Add(_resultBody);

			Show(_result, false);
			_root.Add(_result);
		}

		/// <summary>The sheet fills the safe area (it is the thing being read); absolute, so it sits above the panel and the card.</summary>
		void PlaceResult()
		{
			if (_result == null || _scale <= 0f) return;
			float margin = Tuning.PanelMargin;
			float fullWidth = Screen.width / _scale, fullHeight = Screen.height / _scale;
			_result.style.left = _safeLogical.x + margin;
			_result.style.top = _safeLogical.y + margin;
			_result.style.right = fullWidth - _safeLogical.xMax + margin;
			_result.style.bottom = fullHeight - _safeLogical.yMax + margin;
		}

		/// <summary>The toast and the card's result line open the sheet of the last long answer.</summary>
		void OpenLastLongResult()
		{
			if (_lastLongResult != null) ShowResult(_lastLongResult);
		}

		/// <summary>Opens the sheet on the newest long answer in the log (the Log tab rows open their own).</summary>
		internal static bool ShowLastResult()
		{
			if (_instance == null) return false;
			IList<DevLogEntry> log = _instance._reg.Log;
			for (int i = log.Count - 1; i >= 0; i--)
			{
				if (!IsLongResult(log[i].Message)) continue;
				_instance._hidden = false;
				_instance.ShowResult(log[i]);
				return true;
			}
			return false;
		}
	}
}
#endif
