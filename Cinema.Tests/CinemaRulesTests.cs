using Cinema.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace Cinema.Tests
{
    [TestClass]
    public class CinemaRulesTests
    {
        [TestMethod]
        public void DiscountUsesOldPrice()
        {
            Assert.AreEqual(720m, Rules.Price(800m, 900m, 20));
        }
        [TestMethod]
        public void HighlightOnlyAboveThreshold()
        {
            Assert.IsFalse(Rules.Premium(1000m));
            Assert.IsTrue(Rules.Premium(1000.01m));
        }
        [TestMethod]
        public void PhoneNormalizesLocalPrefix()
        {
            Assert.AreEqual("79112223344", Rules.Phone("8 (911) 222-33-44"));
        }
        [TestMethod]
        public void EmailRejectsMissingDomain()
        {
            Assert.ThrowsException<System.ArgumentException>(() => Rules.Email("viewer@"));
        }
        [TestMethod]
        public void ManagerCannotDeleteOrEditUsers()
        {
            Assert.IsFalse(Rules.CanWrite(2, "Movies", true));
            Assert.IsFalse(Rules.CanWrite(2, "Users", false));
            Assert.IsTrue(Rules.CanWrite(2, "Movies", false));
        }
    }
}
