using System.Linq;
using UnityEngine;

/// Joins the separately written parts of the campus. Called by CampusBuilder.Build().
public static class Assemble
{
    /// After the main buildings and before the trees are planted.
    public static void Sites(Transform root)
    {
        OldCampusBuilder.Build(root); GroundsBuilder.Build(root);
        InteriorBuilder.HallDoor = OldCampusBuilder.HallDoor; InteriorBuilder.HallDoorYaw = CampusBuilder.Yaw(OldCampusBuilder.HallOut); InteriorBuilder.PlacePerson = PersonFactory.PlaceStill; InteriorBuilder.Build(root);
        Vehicles(root);
        DeveloperBoards.Build(root);
    }

    static void Vehicles(Transform root)
    {
        var o = new GameObject("Vehicles").transform; o.SetParent(root);
        var paints = new[] { new Color(.92f, .92f, .90f), new Color(.70f, .72f, .74f), new Color(.10f, .11f, .13f), new Color(.45f, .06f, .07f), new Color(.10f, .20f, .42f) };
        CarFactory.Create(new Vector3(5.5f, .06f, -27), 0, o, paints[0]);           // waiting outside the gate, facing in
        var at = GroundsBuilder.ParkingSpots; var yaw = GroundsBuilder.ParkingYaws;
        for (int i = 0; i < at.Length; i++) if (i % 4 != 1) CarFactory.Create(at[i], yaw[i], o, paints[(i * 3 + 1) % paints.Length]);
        foreach (var p in at) CampusBuilder.keepOut.Add(new Vector3(p.x, p.z, 5));
        CarFactory.CreateBus(CampusBuilder.Admin + CampusBuilder.Turn(CampusBuilder.Yaw(CampusBuilder.Garden - CampusBuilder.Admin)).MultiplyVector(new Vector3(24, .12f, 30)), CampusBuilder.Yaw(CampusBuilder.Garden - CampusBuilder.Admin) + 90, o);
    }

    /// After the visitor exists.
    public static void People(Transform root, Explorer ex)
    {
        ex.menuCentre = CampusBuilder.Garden;
        ex.person = PersonFactory.Create(ex.transform, new Vector3(0, -.98f, 0));
        PersonFactory.CreateCrowd(root, GroundsBuilder.WalkPaths, 30);
        LifeBuilder.Build(root);
        TrafficFactory.Build(root);
    }
}
