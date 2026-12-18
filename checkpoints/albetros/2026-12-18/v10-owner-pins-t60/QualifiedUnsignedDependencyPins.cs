using System;
using System.Collections.Generic;
internal static class QualifiedUnsignedDependencyPins {
    private static readonly Dictionary<string,string> Pins = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
        { @"C3_CORE_DLL.dll", "9730E9F0F526FD606B81CD440799A21F36A297A1019AF7539F0BC3CFE7F98CBB" },
        { @"graphic.dll", "2216C852550998CF0F899F9EEFC009D63D18A939EB23F8BF91E237EBF512E579" },
        { @"GraphicData.dll", "4CAFD5D8C959AD520933FF9FC36ECF7745779BC3A94226450D0C8919BCB0FD58" },
        { @"Role3D.dll", "6ACD3E5C1FC87D0BE4A843DDD726EF62CF067F2D07C2344652434572B8CB235C" },
        { @"TqPackage.dll", "BEA784D2B7F697D180F63847F9B7CD91B19493A6BC36056E5B7E51D922369EA1" },
        { @"TqPackageWdf.dll", "51312489C69CE51205CF2B84768A2BC875468E1177B092FED0ACA0B1EE14C571" },
    };
    internal static bool TryGetHash(string relative,out string hash){return Pins.TryGetValue(relative,out hash);}
}
