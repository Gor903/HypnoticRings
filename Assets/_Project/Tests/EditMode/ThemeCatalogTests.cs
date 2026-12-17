using System;
using System.Linq;
using HR.Core;
using NUnit.Framework;

namespace HR.Tests.EditMode
{
    public sealed class ThemeCatalogTests
    {
        [Test]
        public void Every_theme_has_exactly_one_row()
        {
            var every = ThemeCatalog.Every();
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(Theme)).Cast<Theme>(), every);
            Assert.AreEqual(every.Length, every.Distinct().Count());
        }

        [Test]
        public void Cards_are_the_selectable_families_in_order()
        {
            CollectionAssert.AreEqual(new[]
            {
                Theme.MinimalLight, Theme.Neon, Theme.Deco, Theme.Sumie, Theme.Ocean,
                Theme.Bauhaus, Theme.Crt,
            }, ThemeCatalog.Cards());
        }

        [Test]
        public void Minimal_is_one_card_with_a_light_and_a_dark_variant()
        {
            Assert.IsTrue(ThemeCatalog.HasVariants(Theme.MinimalLight));
            Assert.AreEqual(Theme.MinimalLight, ThemeCatalog.FamilyOf(Theme.MinimalDark));
            CollectionAssert.AreEqual(new[] { Theme.MinimalLight, Theme.MinimalDark },
                ThemeCatalog.VariantsOf(Theme.MinimalLight));
            Assert.IsFalse(ThemeCatalog.HasVariants(Theme.Neon));
        }

        [Test]
        public void Each_row_builds_a_palette_for_its_own_theme()
        {
            foreach (var theme in ThemeCatalog.Every())
                Assert.AreEqual(theme, ThemePalette.For(theme).Theme);
        }
    }
}
