using UnityEngine;

/// <summary>
/// The single authority for the full "terminate an employee" process, shared by every UI entry
/// point (roster card, info card, employee list panel) so termination behaves identically
/// everywhere:
///   1. HR / model — EmployeeLifecycleService.Fire() sets status = Terminated, stamps the
///      separation date, and broadcasts OnFired (the hook any future HR/notification system
///      listens to).
///   2. Record-keeping — the full record is archived (FormerEmployeeArchive) so it survives the
///      avatar despawning and can be used for rehire / union reinstatement / history.
///   3. Roster — the employee is unregistered immediately, so every live list drops them.
///   4. Selection — if they were the outlined/followed employee, the highlight is cleared.
///   5. World — they storm off to the yard exit and despawn (EmployeeTerminationWalk).
///
/// NOTE on "no more paychecks / off the schedule": there is no payroll or attendance system yet
/// (totalWagesPaid is never incremented), so a terminated, unregistered, despawned employee
/// can't be paid or scheduled. When payroll/scheduling are built they must gate on
/// status == Active (and the registry), which already excludes terminated staff.
/// </summary>
public static class EmployeeTerminationService
{
    public static void Terminate(EmployeeIdentity identity, Sprite angryEmote = null, float waveSeconds = 3f, bool quit = false, bool crowd = true)
    {
        if (identity == null || identity.Record == null) return;
        if (identity.Record.status == EmploymentStatus.Terminated || identity.Record.status == EmploymentStatus.Resigned) return;
        var how = quit ? EmploymentStatus.Resigned : EmploymentStatus.Terminated;   // quit = they walked (JobTalkService), same way out
        if (identity.Record.injuryFate != InjuryFate.Recovers) { UIToast.Show($"{identity.Record.employeeName} is already leaving for good.", 3f); return; }

        CoolingTechs.ComeDown(identity);
        AudioManager.Play("ButtonClick");

        // 1) HR / model change (also broadcasts OnFired). Guarantee the status even if the
        //    lifecycle service happens to be missing.
        if (quit) EmployeeLifecycleService.Instance?.Resign(identity.Record.employeeGuid);
        else EmployeeLifecycleService.Instance?.Fire(identity.Record.employeeGuid);
        identity.Record.status = how;
        if (!quit) BossFile.FiredSomebody();

        // 2) Keep the full record on file for rehire / union / history (dedup'd by GUID).
        FormerEmployeeArchive.Instance?.Archive(identity.Record, how);

        // 2.5) The crew has an opinion about it (2026-12-23), and so has whoever they were with.
        bool watched = !quit && crowd && FiringCrowd.Begin(identity);
        RomanceService.PartnerGone(identity, !quit);

        // 3) Drop them off the live roster now; the avatar keeps walking off.
        EmployeeRegistry.Instance?.Unregister(identity);

        // 4) Stop outlining/following them if they were the selected employee.
        if (EmployeeHighlighter.HasInstance && EmployeeHighlighter.Instance.IsHighlighted(identity))
            EmployeeHighlighter.Instance.Clear();

        // 4.5) If they're operating an MHE, vacate it before the storm-off starts — unparents them
        //      from the vehicle, restores their own nav/animator, and parks the vehicle in place
        //      until a new hire re-occupies it.
        PorterService.Release(identity);   // first: a round that ends by itself later would switch their own walking back on
        identity.AssignedSlot?.VacateOperator();

        // 4.6) A guard working the guard shack leaves the post first (their nav / animation scripts come back on).
        GuardPost.Release(identity);

        // 5) Storm-off walk → yard exit → despawn. Anchors come from the guard shack; fall back
        //    to a straight march if the yard manager isn't present. The fallback positions are
        //    zeroed to ground level (Y=0) rather than identity.transform.position.y: if
        //    termination catches the employee elevated on a dock, keeping their current Y would
        //    hand EmployeeTerminationWalk a "ground-level" destination that's actually still up
        //    at dock height, which can make NavMesh.CalculatePath snap onto the dock surface
        //    instead of the ground below it. MarchTo only ever uses XZ for direction (height is
        //    resolved live via NavMesh sampling), so the fallback Y has no effect once on the
        //    ground — it only matters for CalculatePath's nearest-polygon snap.
        var yard = Object.FindAnyObjectByType<TruckYardManager>();
        Vector3 pos = identity.transform.position;
        Vector3 fwd = identity.transform.forward;
        Vector3  stop = (yard != null && yard.GuardExitPost.HasValue)
            ? yard.GuardExitPost.Value : new Vector3(pos.x, 0f, pos.z);
        Vector3? face = yard != null ? yard.GuardShackMain : null;
        Vector3  exit = (yard != null && yard.YardExit.HasValue)
            ? yard.YardExit.Value : new Vector3(pos.x + fwd.x * 20f, 0f, pos.z + fwd.z * 20f);

        var walk = identity.gameObject.AddComponent<EmployeeTerminationWalk>();
        if (watched) walk.WalkOfShame();
        // Car in the lot (2026-12-16, Mr Savage: "terminated people are a pain"): walk to it, drive to the gate, get out,
        // give the guard a piece of their mind, get back in and drive off the property.
        if (!ShiftDutyService.IsHome(identity) && EmployeeCarService.TryGetParkedCar(identity, out var car))
        {
            ShiftDutyService.Forget(identity);
            walk.BeginToCar(car, angryEmote);
            return;
        }
        walk.Begin(stop, face, exit, angryEmote, waveSeconds);
    }
}
