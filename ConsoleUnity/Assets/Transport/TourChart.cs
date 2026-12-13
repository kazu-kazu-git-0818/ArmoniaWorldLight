using System;

namespace PrismLive.Control
{
    internal sealed partial class Show
    {
        public static readonly int[] TourBeats={0,8,16,24,40,48};
        public static readonly int[] TourPads={0,1,3,4,2,5};
        public const int TourEnd=64;
        bool tourActive,tourFinished;
        int tourRow;
        double tourBeatOffset;

        public struct TourStatus
        {
            public bool Playing,Finished;
            public int Row,Bar;
        }

        public TourStatus ReadTour()
        {
            lock(Gate)
            {
                double beat=BeatAt(clock.Elapsed.TotalSeconds);
                AdvanceTourLocked(beat);
                return new TourStatus{Playing=tourActive,Finished=tourFinished,Row=tourRow,
                    Bar=Math.Min(16,1+(int)Math.Floor((beat+tourBeatOffset)/4))};
            }
        }

        public void StartTour()
        {
            lock(Gate)
            {
                origin=clock.Elapsed.TotalSeconds;
                beatAtOrigin=0;
                if((conductor[0]&128)==0)poseWord=0;
                tapCount=0;lastTap=-100;
                pendingPad=-1;
                tourBeatOffset=0;tourRow=0;tourActive=true;tourFinished=false;
                arenaDensity=arenaLook=fxMask=barMode=0;flashUntil=-1;
                transition.Clear();currentPad=-1;
                ApplyPadLocked(TourPads[0],0);
            }
        }

        public void TakeOverTour()
        {
            lock(Gate)
            {
                CommitDueLocked(BeatAt(clock.Elapsed.TotalSeconds));
                tourActive=tourFinished=false;
            }
        }

        // The encoder and stage preview share this scheduler. Use the score's exact
        // boundary for each fade even when several cues pass between two samples.
        void AdvanceTourLocked(double beat)
        {
            if(!tourActive)return;
            while(tourRow+1<TourPads.Length && beat+tourBeatOffset>=TourBeats[tourRow+1])
            {
                tourRow++;
                ApplyPadLocked(TourPads[tourRow],TourBeats[tourRow]-tourBeatOffset);
            }
            if(beat+tourBeatOffset>=TourEnd){tourActive=false;tourFinished=true;}
        }
    }
}
