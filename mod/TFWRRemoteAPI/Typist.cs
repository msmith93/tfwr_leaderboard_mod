using UnityEngine;

namespace TFWRRemoteAPI
{
    /// <summary>Types text into a code window a few characters at a time, with slightly uneven rhythm.</summary>
    internal static class Typist
    {
        private static CodeWindow _cw;
        private static string _text = "", _base = "";
        private static int _done, _at;
        private static float _next, _cps;

        public static int Remaining { get { return _cw == null ? 0 : _text.Length - _done; } }

        public static void Start(CodeWindow cw, string text, int at, float cps)
        {
            string cur = cw.CodeInput.text;
            _cw = cw; _text = text; _base = cur; _done = 0; _cps = Mathf.Max(1f, cps);
            _at = at < 0 || at > cur.Length ? cur.Length : at;
            _next = Time.unscaledTime;
        }

        public static void Update()
        {
            if (_cw == null) return;
            if (_done >= _text.Length) { _cw = null; return; }
            int n = 0;
            while (_done + n < _text.Length && Time.unscaledTime >= _next)
            {
                char c = _text[_done + n];
                n++;
                // Leading indentation arrives at once, like pressing Tab / auto-indent.
                if (c == '\n')
                    while (_done + n < _text.Length && (_text[_done + n] == ' ' || _text[_done + n] == '\t')) n++;
                float d = Random.Range(0.6f, 1.4f) / _cps;
                if (c == '\n') d += 4f / _cps;
                _next += d;
            }
            if (n == 0) return;
            var input = _cw.CodeInput;
            _done += n;
            // The game may normalise the text it is given, so always rebuild from our own copy.
            input.text = _base.Insert(_at, _text.Substring(0, _done));
        }
    }
}
