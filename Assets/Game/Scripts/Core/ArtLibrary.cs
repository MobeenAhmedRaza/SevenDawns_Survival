using System.Collections.Generic;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// Every picture the game can show, looked up by file name. The list is filled by the Editor from
    /// Assets/Art (see ArtImport), so dropping a PNG in there is all it takes to add or replace one.
    /// </summary>
    public class ArtLibrary : ScriptableObject
    {
        /// <summary>
        /// The few pieces of the large UI Pack the game uses, by folder and name. Only these go into a build.
        /// </summary>
        public static readonly string[] UiPieces =
        {
            "UI Blue/button_rectangle_depth_gradient", "UI Blue/button_square_flat", "UI Blue/button_round_flat",
            "Game Icons/audioOn", "Game Icons/contrast", "Game Icons/exit", "Game Icons/gear", "Game Icons/home",
            "Game Icons/information", "Game Icons/joystick", "Game Icons/larger", "Game Icons/locked", "Game Icons/movie",
            "Game Icons/musicOn", "Game Icons/pause", "Game Icons/phone", "Game Icons/question", "Game Icons/return",
            "Game Icons/right", "Game Icons/share2", "Game Icons/shoppingCart", "Game Icons/signal3", "Game Icons/trophy", "Game Icons/unlocked",
            "Game Icons/warning", "Game Icons/wrench",
        };

        // Two lists side by side, because Unity does not save dictionaries.
        public List<string> ids = new List<string>();
        public List<Sprite> sprites = new List<Sprite>();

        Dictionary<string, Sprite> byId;

        public static ArtLibrary Load() => Resources.Load<ArtLibrary>("ArtLibrary");

        /// <summary>The picture with this id, or null if there is none.</summary>
        public Sprite Find(string id)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, Sprite>();
                for (var i = 0; i < ids.Count; i++) byId[ids[i]] = sprites[i];
            }
            return byId.TryGetValue(id, out var sprite) ? sprite : null;
        }

        /// <summary>Every picture id a chapter names: backgrounds, people and choice cards.</summary>
        public static IEnumerable<string> UsedBy(Chapter chapter)
        {
            foreach (var node in chapter.nodes)
            {
                if (!string.IsNullOrEmpty(node.background)) yield return node.background;
                foreach (var entry in node.characters) yield return new CharacterLook(entry).PictureId;
                foreach (var option in node.options)
                    if (!string.IsNullOrEmpty(option.icon)) yield return option.icon;
            }
        }

        void OnValidate() => byId = null;
    }

    /// <summary>
    /// One entry of a node's "characters": an art id and, after a space, how they look.
    /// "CHR_ELIAS scared" changes the face, "CHR_ELIAS run" uses another pose.
    /// </summary>
    public readonly struct CharacterLook
    {
        public static readonly string[] Poses = { "run", "box", "back", "wave", "fever" };

        public readonly string art;    // CHR_ELIAS
        public readonly string look;   // "scared", "run", or empty

        public CharacterLook(string entry)
        {
            var parts = (entry ?? "").Split(' ');
            art = parts[0];
            look = parts.Length > 1 ? parts[1] : "";
        }

        /// <summary>ELIAS, for the pictures named after the person: ELIAS_RUN, ELIAS_PORTRAIT.</summary>
        public string Name => art.StartsWith("CHR_") ? art.Substring(4) : art;

        public bool IsPose => System.Array.IndexOf(Poses, look) >= 0;

        /// <summary>The picture this entry needs: the pose or face if it asks for one, otherwise the standing figure.</summary>
        public string PictureId => look.Length == 0 ? art : Name + "_" + look.ToUpperInvariant();
    }
}
