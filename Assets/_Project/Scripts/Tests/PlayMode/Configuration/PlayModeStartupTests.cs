using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectS.Tests.PlayMode.Configuration
{
    public class PlayModeStartupTests
    {
        [UnityTest]
        [Timeout(10000)]
        public IEnumerator EnterPlayMode_OneFrameYielded_FrameCountAdvances()
        {
            // GIVEN
            int startFrame = Time.frameCount;

            // WHEN
            yield return null;

            // THEN
            Assert.That(Time.frameCount, Is.GreaterThan(startFrame), "Play Mode did not advance a frame.");
        }
    }
}
