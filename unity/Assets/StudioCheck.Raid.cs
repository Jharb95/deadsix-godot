#if DS_STUDIO_CHECK
using System;
using System.Collections;
using System.IO;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

public sealed partial class StudioCheck
{
    // Two QA players share only readiness markers and one short-lived loopback invite.
    string pairFolder;
    void Signal(string step, string body="ok")
    {
        var path = Path.Combine(pairFolder, step);
        File.WriteAllText(path+".tmp", body);
        File.Move(path+".tmp", path);
    }

    IEnumerator AwaitStep(string step, Func<bool> condition=null)
    {
        label = step;
        deadline = Time.realtimeSinceStartup+54f;
        Debug.Log("DSTEST waiting for "+step);
        while (!(condition?.Invoke() ?? File.Exists(Path.Combine(pairFolder,step)))) yield return null;
        Check(true,step);
    }

    IEnumerator PrivateRaidCheck()
    {
        bool host = args.Contains("-raidHost");
        bool owner = args.Contains("-guestOwnsClub") != host;
        ClubIdentity.WithoutKey = !owner;  // both QA players run as the same Windows user
        pairFolder = args[Array.IndexOf(args,"-raidPair")+1];
        Application.targetFrameRate = 60;
        string side = host ? "Host" : "Guest";
        Net.Failed += error => Debug.Log("DSTEST connection "+error);
        Net.Left += error => Debug.Log("DSTEST disconnected "+error);
        DeadSix.Profile.Forget();
        var profile = DeadSix.Profile.Me;
        profile.news="";
        profile.role="squad";
        profile.mates=false;
        Loading.Go("Home");
        yield return Ready("Home","PairHome"+side);
        HomeGame.Now.Use(HomeSpot.What.Door);
        yield return Frames(8);
        if(host) {
            yield return WithUI("RaidInvite");
            Check(Click("HOST RAID"),"host button");
            yield return AwaitStep("host local invite",()=>Net.Code.Length==36 && Net.PrivateRaid && Net.IsHost);
            var old=Net.Code;
            Check(Click("LEAVE GROUP"),"stop hosting");
            yield return Frames(8);
            Check(Click("HOST RAID"),"reopen lobby");
            yield return Frames(8);
            Check(Net.Code!=old && Net.Code.Length==36,"fresh invite");
            Signal("invite",Net.Code);
        } else {
            yield return AwaitStep("invite");
            var ticket=File.ReadAllText(Path.Combine(pairFolder,"invite"));
            void Enter(string value) {
                var field=FindObjectsByType<InputField>(FindObjectsInactive.Exclude).FirstOrDefault(x=>x.name=="Raid invite");
                Check(field,"invite field");
                if(field)field.text=value;
                Check(Click("JOIN"),"join button");
            }
            Enter(ticket.Substring(0,35)+(ticket.EndsWith("1")?"0":"1"));
            yield return AwaitStep("bad invitation declined",()=>!Net.Online && !HomeGame.Now.Connecting);
            yield return Frames(12);
            Enter(ticket);
        }
        yield return AwaitStep("two players in lobby",()=>Net.Online && Net.PrivateRaid && Net.People.Count==2);
        yield return Frames(14);
        Check(Net.IsHost==host && (host||Net.Code=="") && !Net.FromOutside,"loopback identity");
        Check(Net.CanUseClub == owner,"profile permission independent of host role");
        if (Net.CanUseClub != owner) { Signal(side+"-key-error"); yield break; }
        yield return AwaitStep("verified owner in roster",()=>Net.People.Keys.Count(Net.ClubDriver)==1 && Net.ClubDriver(Net.MyId)==owner);
        Check(Click("Borrow E30") && HomeGame.BorrowRedline && !profile.Owns("falke"),"temporary Classic loan");
        yield return WithUI("Raid"+side);
        if(!host) {
            Check(Click("READY UP"),"ready");
            yield return Frames(14);
            Check(Click("CANCEL READY"),"unready");
            yield return Frames(5);
            Check(Click("READY UP"),"ready again");
            Signal("ready");
        } else {
            yield return AwaitStep("ready");
            Check(Click("START RAID"),"start raid");
        }
        yield return Ready("City","PairRaid"+side,true);
        var raid=FindAnyObjectByType<RaidGame>();
        Check(raid && Net.Mode=="raid" && Net.PrivateRaid,"private extraction");
        if(!raid)yield break;
        yield return AwaitStep("own vehicle",()=>raid.Inside && Car.Mine && Car.Mine.Drive.Sim);
        var player=Player.Here;
        player.vitals.god=true;
        var mine=Car.Mine;
        Check(!mine.Passenger && !mine.Drive.Sim.Club && mine.DrivingHere,"starts as Classic driver");
        yield return AwaitStep("two E30 drivers",()=>raid.fighters.Count(f=>!f.bot && f.alive)==2 &&
            FindObjectsByType<Car>(FindObjectsInactive.Exclude).Count(c=>c.Drive && c.Drive.Sim && c.taken)==1);
        var other=FindObjectsByType<Car>(FindObjectsInactive.Exclude).Single(c=>c.Drive && c.Drive.Sim && c.taken);
        Check(raid.fighters.Where(f=>!f.bot&&f.alive).All(f=>f.team==raid.Me.team),"same squad");
        Check(mine!=other && mine.Drive.driven && other.Drive.Remote,"independent drive authority");
        var gap=mine.transform.InverseTransformPoint(other.transform.position);
        Check(Mathf.Abs(gap.x)>3.25f || Mathf.Abs(gap.z)>14f, "door clearance "+gap);
        yield return KeyDown(Key.B,12);
        Check(mine.Drive.Sim.Club==owner,"Club reserved to Windows owner");
        if(owner){
            yield return AwaitStep("other driver parked");
            Check(!other.Drive.Sim.Club,"other Classic stays independent");
            yield return AwaitStep("passenger seated",()=>raid.fighters.Any(f=>!f.bot&&f.body&&f.body.passenger&&f.body.ride==mine&&f.body.Sits));
            yield return AwaitStep("passenger ready");
            Check(mine.DrivingHere && mine.Drive.Sim.Club,"passenger did not take control");
            var start=mine.transform.position;
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
            yield return new WaitForSeconds(1.25f);
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            Check((mine.transform.position-start).magnitude>1 && mine.Drive.Velocity.magnitude>2,"driver moves shared vehicle, km/h "+mine.Drive.Velocity.magnitude*3.6f);
            yield return WithUI("RaidDriver");
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Space));
            yield return AwaitStep("driver stopped",()=>mine.Drive.Velocity.magnitude<.5f);
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return AwaitStep("passenger left seat");
            yield return AwaitStep("seat empty",()=>!raid.fighters.Any(f=>f.body&&f.body.passenger));
            Check(mine.DrivingHere && mine.Drive.driven,"driver stays in control");
            Signal("done");
            if(host) {
            yield return AwaitStep("guest disconnected",()=>Net.People.Count==1);
            yield return Frames(12);
            Check(!other && mine && mine.DrivingHere,"guest car removed, driver still seated");
            }
        } else {
            yield return AwaitStep("owner Club replicated",()=>other.Drive.Sim.Club);
            yield return WithUI("RaidConvoy");
            yield return KeyDown(Key.W,8);
            yield return AwaitStep("guest car stopped",()=>mine.Drive.Velocity.magnitude<.95f);
            yield return KeyDown(Key.E);
            yield return AwaitStep("on foot",()=>!Car.Mine);
            Check(!mine.Drive.Sim.Running,"guest vehicle parks");
            other.Use(player);
            Check(!Car.Mine && other.taken,"Club driver seat reserved");
            Signal("other driver parked");
            var handle=other.RightDoor;
            var outside=handle+other.transform.right*.90f;
            var ground=other.transform.position.y+.12f;
            player.move.Teleport(new Vector3(outside.x,ground,outside.z),other.transform.eulerAngles.y-90);
            player.move.pitch=-27f;
            yield return new WaitForSeconds(.7f);
            var door=other.GetComponent<PassengerDoor>();
            bool reached = door && door.HasDot && Usable.InReach(player)==door;
            Check(reached,"right door reachable");
            if (!reached) Debug.Log("DSTEST boarding distance "+Vector3.Distance(handle,player.view.transform.position)+" available="+(door && door.HasDot)+" position="+player.transform.position+" handle="+handle);
            yield return WithUI("RaidBoarding");
            yield return KeyDown(Key.E);
            yield return AwaitStep("riding in owner car",()=>Car.Mine==other && other.Passenger && other.Seated);
            yield return new WaitForSeconds(.75f);
            yield return KeyDown(Key.B);
            Check(other.Drive.Sim.Club && !other.Drive.driven && other.Drive.Remote,"passenger cannot tune or steer");
            yield return WithUI("RaidPassenger");
            yield return KeyDown(Key.V);
            yield return new WaitForSeconds(.65f);
            yield return WithUI("RaidCockpit");
            yield return KeyDown(Key.V);
            yield return new WaitForSeconds(.65f);
            Signal("passenger ready");
            yield return AwaitStep("guest sees movement",()=>other.Drive.Velocity.magnitude>1.8f);
            yield return KeyDown(Key.E);
            Check(Car.Mine==other && other.Passenger && (player.transform.position-other.transform.position).magnitude<1.6f,"passenger follows and cannot exit at speed");
            yield return AwaitStep("passenger stopped",()=>other.Drive.Velocity.magnitude<.75f);
            yield return Frames(16);
            yield return KeyDown(Key.E);
            yield return AwaitStep("passenger exits",()=>!Car.Mine);
            Check(!player.move.seat && other.Drive.Remote && other.taken,"walk away without driving");
            Signal("passenger left seat");
            yield return AwaitStep("done");
            if(host) {
                yield return AwaitStep("driver disconnected",()=>Net.People.Count==1);
                yield return Frames(12);
                Check(!other && mine && !Car.Mine,"owner's Club removed when they leave");
            }
        }
        Check(!profile.Owns("falke"),"no garage ownership change");
        Net.Leave();
    }
}
#endif
