using System;

namespace DeploymentSounds
{
    internal enum MechanismState { Closed, Opening, Opened, Closing, Interrupted, Broken }
    internal enum MotionEvent { None, Start, Reverse, Complete, Interrupt, Break }

    internal struct MotionSample
    {
        public readonly float Position;
        public readonly bool CanMove, Broken, AtClosed, AtOpened;

        public MotionSample(float position, bool canMove, bool atClosed, bool atOpened, bool broken = false)
        {
            Position = position;
            CanMove = canMove;
            AtClosed = atClosed;
            AtOpened = atOpened;
            Broken = broken;
        }
    }

    internal sealed class MotionState
    {
        private const float MinimumTravel = 0.00005f;
        private const double StallSeconds = 0.18;
        private float position;
        private double lastTravel;
        private bool armed;
        public MechanismState State { get; private set; }
        public bool IsMoving => State == MechanismState.Opening || State == MechanismState.Closing;

        public void Reset(MotionSample sample, double now)
        {
            position = sample.Position;
            lastTravel = now;
            // A mechanism already moving at discovery stays silent until it settles.
            armed = !sample.CanMove || sample.AtClosed || sample.AtOpened;
            State = RestingState(sample);
        }

        public MotionEvent Observe(MotionSample sample, double now)
        {
            if (sample.Broken)
            {
                bool wasBroken = State == MechanismState.Broken;
                Reset(sample, now);
                return wasBroken ? MotionEvent.None : MotionEvent.Break;
            }

            if (State == MechanismState.Broken)
            {
                Reset(sample, now);
                return MotionEvent.None;
            }

            if (!armed)
            {
                if (Math.Abs(sample.Position - position) >= MinimumTravel)
                    lastTravel = now;
                position = sample.Position;
                armed = !sample.CanMove || sample.AtClosed || sample.AtOpened;
                State = RestingState(sample);
                return MotionEvent.None;
            }

            float delta = sample.Position - position;
            bool travelled = Math.Abs(delta) >= MinimumTravel;
            if (travelled)
            {
                position = sample.Position;
                lastTravel = now;
            }

            if (IsMoving)
            {
                bool opening = State == MechanismState.Opening;
                bool reached = opening ? sample.AtOpened : sample.AtClosed;
                if (reached && (!travelled || (delta > 0) == opening))
                {
                    State = RestingState(sample);
                    return MotionEvent.Complete;
                }

                if (!sample.CanMove || now - lastTravel >= StallSeconds)
                {
                    State = RestingState(sample);
                    return MotionEvent.Interrupt;
                }

                if (travelled && (delta > 0) != opening)
                {
                    State = delta > 0 ? MechanismState.Opening : MechanismState.Closing;
                    return MotionEvent.Reverse;
                }

                return MotionEvent.None;
            }

            if (sample.CanMove && !sample.AtClosed && !sample.AtOpened && travelled)
            {
                State = delta > 0 ? MechanismState.Opening : MechanismState.Closing;
                return MotionEvent.Start;
            }

            State = RestingState(sample);
            return MotionEvent.None;
        }

        private static MechanismState RestingState(MotionSample sample)
        {
            if (sample.Broken) return MechanismState.Broken;
            if (sample.AtClosed) return MechanismState.Closed;
            if (sample.AtOpened) return MechanismState.Opened;
            return MechanismState.Interrupted;
        }
    }
}
