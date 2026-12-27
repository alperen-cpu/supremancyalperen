using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Game.Tests
{
    /// <summary>A letter missing from the game's font looks fine on a computer, which borrows it, and is "?" on a phone.</summary>
    public class FontTests
    {
        [TestCase("Lato-Bold"), TestCase("Lato-Black")]
        public void FontHasEveryLetterOnScreen(string name)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>($"Assets/Game/UI/Fonts/{name}.ttf");
            Assert.AreEqual(FontEngineError.Success, FontEngine.LoadFontFace(font, 32));
            Assert.IsFalse(FontEngine.TryGetGlyphIndex(0x2715, out _), "the check itself must notice a missing letter");
            var missing = new List<string>();
            foreach (string path in Directory.GetFiles("Assets/Game", "*.*", SearchOption.AllDirectories))
            {
                if (path.Contains("Tests") || path.Contains("Editor") || !(path.EndsWith(".cs") || path.EndsWith(".uxml") || path.EndsWith(".json"))) continue;
                string text = Regex.Replace(File.ReadAllText(path), @"(?m)//.*$", "");
                foreach (char c in text.Distinct())
                    if (c > 126 && c != 0xFEFF && !path.EndsWith("Manners.cs") && !FontEngine.TryGetGlyphIndex(c, out _)) missing.Add($"{path}: {c}");
            }
            Assert.IsEmpty(missing);
        }
    }
}
