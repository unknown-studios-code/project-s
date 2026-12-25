using System.Threading;
using NUnit.Framework;

namespace ProjectS.Tests.EditMode.Core
{
    public class AllocationCounterTests
    {
        private object _garbage;
        private bool _isCounting;
        private bool _isMade;

        [SetUp]
        public void SetUp()
        {
            _garbage = null;
            _isCounting = false;
            _isMade = false;
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(40)]
        public void Count_ObjectsMadeOnThisThread_CountsEachOfThem(int objects)
        {
            // GIVEN
            void allocate()
            {
                for (int i = 0; i < objects; i++)
                {
                    _garbage = new object();
                }
            }

            // WHEN
            int count = AllocationCounter.Count(allocate);

            // THEN
            Assert.That(count, Is.EqualTo(objects), "A counter that misses garbage lets every allocation test pass.");
            Assert.That(_garbage != null, Is.EqualTo(objects > 0), "The objects must have been made.");
        }

        [Test]
        public void Count_ObjectMadeOnAnotherThread_CountsNone()
        {
            // GIVEN
            var other = new Thread(MakeObjectWhileCounting);
            other.Start();

            // WHEN
            int count = AllocationCounter.Count(WaitForObject);
            other.Join();

            // THEN
            Assert.That(_garbage, Is.Not.Null, "The other thread must have made its object while the count ran.");
            Assert.That(count, Is.Zero, "What another thread allocates is not garbage of the code under test.");
        }

        private void MakeObjectWhileCounting()
        {
            while (!Volatile.Read(ref _isCounting))
            {
                Thread.SpinWait(1);
            }

            _garbage = new object();
            Volatile.Write(ref _isMade, true);
        }

        private void WaitForObject()
        {
            Volatile.Write(ref _isCounting, true);
            while (!Volatile.Read(ref _isMade))
            {
                Thread.SpinWait(1);
            }
        }
    }
}
