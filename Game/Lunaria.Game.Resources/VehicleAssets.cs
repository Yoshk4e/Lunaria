using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed class VehicleAssets
{
    private readonly Dictionary<uint, PVehicleTable> _vehicles;
    private readonly Dictionary<uint, PVehicleSkinTable> _skins;

    internal VehicleAssets(GameData data)
    {
        _vehicles = data.PVehicleTable.Values.ToDictionary(row => row.Id);
        _skins = data.PVehicleSkinTable.Values.ToDictionary(row => row.Id);
        StarterVehicleId = data.Policy.StarterVehicleId;

        if (_vehicles.Count == 0 || !_vehicles.ContainsKey(StarterVehicleId)
                                 || _vehicles.Values.Any(row => row.Id == 0 || row.Id > int.MaxValue || row.PawnId == 0))
            throw new ResourceException("P_VehicleTable.json", "invalid vehicles or server starterVehicleId");

        foreach (var skin in _skins.Values)
        {
            var item = data.Items.Get(skin.GoodsId);

            if (skin.Id == 0 || skin.Id > int.MaxValue || !_vehicles.ContainsKey(skin.VehicleType)
                || item is null || item.UseType != (int)ItemUseType.AddVehicleSkin || !item.Param.SequenceEqual([skin.Id]))
                throw new ResourceException("P_VehicleSkinTable.json", $"invalid skin or unlock item at {skin.Id}");
        }

        foreach (var vehicle in _vehicles.Keys)
            if (!_skins.Values.Any(row => row.VehicleType == vehicle))
                throw new ResourceException("P_VehicleSkinTable.json", $"vehicle {vehicle} has no default skin");
    }

    public uint StarterVehicleId { get; }
    public IEnumerable<uint> Ids => _vehicles.Keys.Order();
    public bool Exists(uint id) => _vehicles.ContainsKey(id);
    public PVehicleSkinTable? Skin(uint id) => _skins.GetValueOrDefault(id);

    public uint DefaultSkin(uint vehicle) =>
        _skins.Values.Where(row => row.VehicleType == vehicle).OrderBy(row => row.Sort).ThenBy(row => row.Id).First().Id;
}
