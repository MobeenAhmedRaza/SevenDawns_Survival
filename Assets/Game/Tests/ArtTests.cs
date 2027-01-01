using System.Collections.Generic;
using NUnit.Framework;

namespace SevenDawns.Tests
{
    /// <summary>Checks that every picture the story, endings and shop name is in Assets/Art.</summary>
    public class ArtTests
    {
        [Test]
        public void EveryPictureTheGameNames_Exists()
        {
            var library = ArtLibrary.Load();
            Assert.IsNotNull(library, "Run Seven Dawns > Refresh Art.");

            var used = new SortedSet<string>(ArtLibrary.UiPieces);
            for (var i = 1; i <= 5; i++) used.UnionWith(ArtLibrary.UsedBy(Chapter.Load("chapter" + i)));
            foreach (var ending in EndingTable.Load().endings) used.Add(ending.art);
            foreach (var item in ShopCatalog.Load().items) used.Add("SHOP_" + item.id.ToUpperInvariant());

            used.RemoveWhere(id => library.Find(id) != null);
            Assert.IsEmpty(used, "No picture in Assets/Art for: " + string.Join(", ", used));
        }

        [TestCase("CHR_ELIAS", "CHR_ELIAS", false)]
        [TestCase("CHR_ELIAS scared", "ELIAS_SCARED", false)]
        [TestCase("CHR_ELIAS run", "ELIAS_RUN", true)]
        public void ACharacterEntry_NamesItsPicture(string entry, string picture, bool isPose)
        {
            var look = new CharacterLook(entry);
            Assert.AreEqual(picture, look.PictureId);
            Assert.AreEqual(isPose, look.IsPose);
        }
    }
}
