using System.IO;
using Game.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class MannersTests
    {
        /// <summary>With the long list the server uses.</summary>
        [OneTimeSetUp]
        public void Learn() => Manners.Learn(File.ReadLines(Path.Combine(Application.dataPath, "../Server/Words/kufur-tr.txt")));

        [TestCase("Işık İsmail"), TestCase("Şık Ali"), TestCase("Sıkı Dost"), TestCase("Bayramköy"), TestCase("Ana Kraliçe"), TestCase("Feriştah"), TestCase("Cim Bom"), TestCase("Abaza Beyi"), TestCase("Ata Sakin"), TestCase("Hamsici"), TestCase("Koruyarak"), TestCase("Mekancık"), TestCase("Megavat"), TestCase("Sikke"), TestCase("Şike Yok"), TestCase("Müzikçi Sıla"), TestCase("Gökhan"), TestCase("Nazım"), TestCase("Nazife"), TestCase("Amir"), TestCase("Ocan"), TestCase("Sikorsky"), TestCase("Musiki"), TestCase("Klasik Ali"), TestCase("Göte"), TestCase("Picasso"), TestCase("Nijer 61"), TestCase("Robot"), TestCase("Oyuncu 12"), TestCase("Ömer"), TestCase("田中")]
        public void OrdinaryNamesPass(string name) => Assert.IsTrue(Manners.Allows(name));

        [TestCase("orospu"), TestCase("OROSPU61"), TestCase("s1kt1r"), TestCase("S.i.k.t.i.r"), TestCase("siiiktir"), TestCase("a m k"), TestCase("AMK"), TestCase("Ali amk"), TestCase("piç"), TestCase("Göt"), TestCase("yarrrak"), TestCase("fuuuck"), TestCase("N1gger"), TestCase("ADMİN"), TestCase("Yönetici"), TestCase("yavşak"), TestCase("YAVŞAK 34"), TestCase("sürtük"), TestCase("kancık"), TestCase("Ali taşşak"), TestCase("götlek"), TestCase("puşttur"), TestCase("oruspu"), TestCase("hsktr"), TestCase("sıktır git"), TestCase("sıçarım"), TestCase("yarak 61"), TestCase("amcık"), TestCase("amkkk")]
        public void BadNamesDoNot(string name) => Assert.IsFalse(Manners.Allows(name));
    }
}
