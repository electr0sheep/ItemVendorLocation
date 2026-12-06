using Lumina.Excel.Sheets;
using System;

namespace ItemVendorLocation.Models
{
    public class NpcLocation
    {
        public NpcLocation(float x, float y, TerritoryType territoryType, uint? map = null)
        {
            X = x;
            Y = y;
            TerritoryExcel = territoryType;
            MapId = map != null ? (uint)map : territoryType.Map.RowId;
        }

        public TerritoryType TerritoryExcel { get; set; }

        private Map MapExcel => Service.DataManager.GetExcelSheet<Map>().GetRow(MapId);

        public float MapX => ToMapCoordinate(X, MapExcel.SizeFactor, MapExcel.OffsetX);
        public float MapY => ToMapCoordinate(Y, MapExcel.SizeFactor, MapExcel.OffsetY);
        public float X { get; }
        public float Y { get; }
        public uint TerritoryType => TerritoryExcel.RowId;
        // Housing vendors have no fixed place and are all filed under this territory
        public bool IsPlayerHousing => TerritoryType == 282;
        public uint MapId { get; }

        // TODO: This needs to be removed. This is an exact duplicate of Dalamud/Game/Text/SeStringHandling/Payloads/MapLinkPayload#ConvertRawPositionToMapCoordinate.cs
        private static float ToMapCoordinate(float val, float scale, short offset)
        {
            var c = scale / 100.0f;

            val = (val + offset) * c;

            return (41.0f / c * ((val + 1024.0f) / 2048.0f)) + 1;
        }
    }
}