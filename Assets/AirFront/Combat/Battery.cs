using System;
using AirFront.Flight;
using UnityEngine;

namespace AirFront.Combat
{
    [Serializable]
    public struct GunStatus
    {
        public int left, right, delay, next, mainShots, smallShots;
        public int armour, remaining, damage, target, reportTicks;
        public Result result;
    }

    // Частота стенда 50 Гц. Два независимых таймера заряжания и общий интервал чередования.
    public sealed class Battery
    {
        public const int Reload=650, Interval=325, AutoInterval=1;
        public GunStatus status;
        int previousTrigger, autoDelay;

        public void Reset(int trigger)
        {
            previousTrigger=trigger;
            status=default;
            autoDelay=0;
        }

        public int Step(PilotCommand input,bool enabled,out Round type)
        {
            type=input.gatling ? Round.APDS20 : input.highExplosive ? Round.HE203 : Round.AP203;
            if(status.left>0) status.left--;
            if(status.right>0) status.right--;
            if(status.delay>0) status.delay--;
            if(status.reportTicks>0) status.reportTicks--;
            if(autoDelay>0) autoDelay--;
            bool fire=input.firing || input.trigger!=previousTrigger;
            previousTrigger=input.trigger;
            if(!enabled || !fire) return -1;
            if(input.gatling)
            {
                if(autoDelay>0) return -1;
                status.smallShots++;
                autoDelay=AutoInterval;
                return 2;
            }
            int barrel=status.next;
            if(status.delay>0 || (barrel==0?status.left:status.right)>0) return -1;
            if(barrel==0) status.left=Reload;
            else status.right=Reload;
            status.delay=Interval;
            status.next=1-barrel;
            status.mainShots++;
            return barrel;
        }

        public void Report(Result result,int target,int armour,int damage,int remaining)
        {
            status.result=result;
            status.target=target;
            status.armour=armour;
            status.damage=damage;
            status.remaining=remaining;
            status.reportTicks=145;
        }
    }
}
