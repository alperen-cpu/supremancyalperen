using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class MannersTests
    {
        [TestCase("Alperen"), TestCase("Müzikçi Sıla"), TestCase("Gökhan"), TestCase("Nazım"), TestCase("Nazife"), TestCase("Amir"), TestCase("Ocan"), TestCase("Sikorsky"), TestCase("Musiki"), TestCase("Klasik Ali"), TestCase("Göte"), TestCase("Picasso"), TestCase("Nijer 61"), TestCase("Robot"), TestCase("Oyuncu 12"), TestCase("Ömer"), TestCase("田中")]
        public void OrdinaryNamesPass(string name) => Assert.IsTrue(Manners.Allows(name));

        [TestCase("orospu"), TestCase("OROSPU61"), TestCase("s1kt1r"), TestCase("S.i.k.t.i.r"), TestCase("siiiktir"), TestCase("a m k"), TestCase("AMK"), TestCase("Ali amk"), TestCase("piç"), TestCase("Göt"), TestCase("yarrrak"), TestCase("fuuuck"), TestCase("N1gger"), TestCase("ADMİN"), TestCase("Yönetici")]
        public void BadNamesDoNot(string name) => Assert.IsFalse(Manners.Allows(name));
    }
}
