using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MmoSlice.Tests
{
    public sealed class SnapshotTests
    {
        #region Tests

        private const float Interval = 1f / 15f;

        private static SnapshotBuffer NewBuffer(int capacity = 16)
        {
            return new SnapshotBuffer(capacity, Interval, 0.2f, 4f);
        }

        [Test]
        public void Sample_EmptyBufferHasNothingToShow()
        {
            Assert.IsFalse(NewBuffer().Sample(1d, out _, out _));
        }

        [Test]
        public void Sample_InterpolatesBetweenTheTwoSurroundingSnapshots()
        {
            SnapshotBuffer buffer = NewBuffer();
            buffer.Add(1d, new Vector2(0f, 0f), 0f);
            buffer.Add(1.1d, new Vector2(1f, 0f), 90f);

            Assert.IsTrue(buffer.Sample(1.05d, out Vector2 position, out float yaw));
            Assert.AreEqual(0.5f, position.x, 0.001f);
            Assert.AreEqual(45f, yaw, 0.01f);
        }

        [Test]
        public void Sample_BeforeTheOldestSnapshotHoldsTheOldest()
        {
            SnapshotBuffer buffer = NewBuffer();
            buffer.Add(1d, new Vector2(2f, 3f), 10f);
            buffer.Add(1.1d, new Vector2(3f, 3f), 10f);
            buffer.Sample(0.5d, out Vector2 position, out _);

            Assert.AreEqual(new Vector2(2f, 3f), position);
        }

        [Test]
        public void Sample_ExtrapolatesBrieflyThenStops()
        {
            SnapshotBuffer buffer = NewBuffer();
            buffer.Add(1d, new Vector2(0f, 0f), 0f);
            buffer.Add(1.1d, new Vector2(1f, 0f), 0f);

            buffer.Sample(1.15d, out Vector2 shortly, out _);
            buffer.Sample(5d, out Vector2 muchLater, out _);

            Assert.AreEqual(1.5f, shortly.x, 0.001f);
            Assert.AreEqual(3f, muchLater.x, 0.001f);
        }

        [Test]
        public void Add_DropsOutOfOrderSnapshots()
        {
            SnapshotBuffer buffer = NewBuffer();
            buffer.Add(1d, Vector2.zero, 0f);
            buffer.Add(1.1d, Vector2.one, 0f);

            Assert.IsFalse(buffer.Add(1.05d, new Vector2(9f, 9f), 0f));
            Assert.IsFalse(buffer.Add(1.1d, new Vector2(9f, 9f), 0f));
            Assert.AreEqual(2, buffer.Count);
        }

        [Test]
        public void Add_TeleportDiscardsHistorySoNothingSlidesAcrossTheMap()
        {
            SnapshotBuffer buffer = NewBuffer();
            buffer.Add(1d, Vector2.zero, 0f);
            buffer.Add(1.066d, new Vector2(0.4f, 0f), 0f);
            buffer.Add(1.133d, new Vector2(40f, 40f), 0f);
            buffer.Sample(1.1d, out Vector2 position, out _);

            Assert.AreEqual(1, buffer.Count);
            Assert.AreEqual(new Vector2(40f, 40f), position);
        }

        [Test]
        public void Add_FirstSnapshotAfterIdleDoesNotStretchTheMoveOverTheWholeGap()
        {
            SnapshotBuffer buffer = NewBuffer();
            buffer.Add(1d, Vector2.zero, 0f);
            buffer.Add(2d, new Vector2(0.4f, 0f), 0f);
            buffer.Sample(1.5d, out Vector2 duringIdle, out _);
            buffer.Sample(2d - Interval * 0.5f, out Vector2 duringMove, out _);

            Assert.AreEqual(0f, duringIdle.x, 0.001f);
            Assert.AreEqual(0.2f, duringMove.x, 0.01f);
        }

        [Test]
        public void Add_KeepsOnlyTheNewestSnapshotsWhenFull()
        {
            SnapshotBuffer buffer = NewBuffer(4);

            for (int i = 0; i < 10; i++)
            {
                buffer.Add(1d + i * Interval, new Vector2(i * 0.1f, 0f), 0f);
            }

            buffer.Sample(0d, out Vector2 oldest, out _);

            Assert.AreEqual(4, buffer.Count);
            Assert.AreEqual(0.6f, oldest.x, 0.001f);
        }

        [Test]
        public void Clock_FirstSnapshotSetsTheOffset()
        {
            InterpolationClock clock = new InterpolationClock();
            clock.OnSnapshot(100d, 12d);

            Assert.IsTrue(clock.Initialized);
            Assert.AreEqual(100d - 0.15d, clock.RenderTime(12d, 0.15d), 0.0001d);
        }

        [Test]
        public void Clock_SmallArrivalJitterIsSmoothedNotFollowed()
        {
            InterpolationClock clock = new InterpolationClock();
            clock.OnSnapshot(100d, 12d);
            clock.OnSnapshot(100.066d, 12.106d);

            Assert.AreEqual(-88d + 0.004d, clock.Offset, 0.0001d);
        }

        [Test]
        public void Clock_LargeJumpResynchronizesAtOnce()
        {
            InterpolationClock clock = new InterpolationClock();
            clock.OnSnapshot(100d, 12d);
            clock.OnSnapshot(200d, 13d);

            Assert.AreEqual(-187d, clock.Offset, 0.0001d);
        }

        [Test]
        public void Link_DeliversOnlyAfterTheLatencyHasPassed()
        {
            LinkConditioner<int> link = new LinkConditioner<int>(new FixedRandomSource(0.5f));
            List<int> delivered = new List<int>();
            link.Send(7, 10d, 100f, 0f, 0f);

            link.Receive(10.05d, delivered);
            Assert.AreEqual(0, delivered.Count);

            link.Receive(10.1d, delivered);
            Assert.AreEqual(1, delivered.Count);
            Assert.AreEqual(7, delivered[0]);
            Assert.AreEqual(0, link.Queued);
        }

        [Test]
        public void Link_DropsPacketsAtTheConfiguredLossRate()
        {
            LinkConditioner<int> link = new LinkConditioner<int>(new SeededRandomSource(5));

            for (int i = 0; i < 2000; i++)
            {
                link.Send(i, 0d, 0f, 0f, 25f);
            }

            Assert.AreEqual(500f, link.Dropped, 80f);
            Assert.AreEqual(2000, link.Dropped + link.Queued);
        }

        [Test]
        public void Link_JitterStaysInsideItsBounds()
        {
            LinkConditioner<int> link = new LinkConditioner<int>(new SeededRandomSource(9));
            List<int> delivered = new List<int>();

            for (int i = 0; i < 200; i++)
            {
                link.Send(i, 0d, 100f, 30f, 0f);
            }

            link.Receive(0.0699d, delivered);
            Assert.AreEqual(0, delivered.Count);

            link.Receive(0.1301d, delivered);
            Assert.AreEqual(200, delivered.Count);
        }

        #endregion
    }
}
