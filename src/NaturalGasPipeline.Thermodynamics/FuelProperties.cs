namespace NaturalGasPipeline.Thermodynamics;

/// <summary>
/// Dry ISO 6976:2016 fuel properties. J/kg, J/m³ at 288.15 K and 101325 Pa,
/// combustion at CombustionK, air and products in kg/kg fuel. CO₂ includes
/// incoming CO₂. Dry air contains 20.946 mol% oxygen. See docs/FUEL_PROPERTIES.md.
/// </summary>
public sealed record FuelProperties(
    double LhvJPerKg, double HhvJPerKg, double AirKgPerKg, double Co2KgPerKg,
    double WaterKgPerKg, double LowerWobbeJPerM3, double UpperWobbeJPerM3,
    double RelativeDensity, double LhvJPerM3, double HhvJPerM3,
    double FormedCo2KgPerKg, double MolarMassKgPerMol, double CompressionFactor,
    double CombustionK)
{
    public const double MeasurementK = 288.15;
    public const double MeasurementPa = 101325;
    private const double DryAirGramsPerMol = 28.96546;

    /// <summary>Dry single-phase gas, complete combustion at 298.15 K. SI output.</summary>
    public static FuelProperties Calculate(GasMixture gas) => Calculate(gas, 298.15);

    /// <summary>
    /// Dry single-phase fuel at reference conditions. Accepts 288.15 or 298.15 K
    /// combustion basis. Complete combustion to CO₂, water and SO₂. No excess air.
    /// </summary>
    public static FuelProperties Calculate(GasMixture gas, double combustionK)
    {
        if (gas is null) throw new ArgumentNullException(nameof(gas));
        if (combustionK != 298.15 && combustionK != 288.15)
            throw new ArgumentOutOfRangeException(nameof(combustionK));
        gas.ValidateComposition();
        double mass = 0, sum = 0, lower = 0, upper = 0;
        double oxygen = 0, carbon = 0, water = 0, inletCo2 = 0;
        foreach (var component in gas.Components)
        {
            double x = component.MoleFraction;
            if (!double.IsFinite(x)) throw new ArgumentException("Non-finite fuel mole fraction.", nameof(gas));
            if (x == 0) continue;
            var d = Data(component.Name);
            mass += x * d.GramsPerMol;
            sum += x * d.Summation;
            lower += x * (combustionK == 298.15 ? d.L25 : d.L15);
            upper += x * (combustionK == 298.15 ? d.H25 : d.H15);
            oxygen += x * d.Oxygen;
            carbon += x * d.Carbon;
            water += x * d.Water;
            if (component.Name == "CarbonDioxide") inletCo2 += x;
        }

        double z = 1 - sum * sum;
        if (z < 0.9 || lower <= 0 || oxygen <= 0)
            throw new ArgumentException("Expected combustible dry gas with Z ≥ 0.9 and positive air demand.", nameof(gas));
        double relative = mass / DryAirGramsPerMol * 0.999595 / z;
        double molPerM3 = MeasurementPa / (8.3144621 * MeasurementK * z);
        double lv = lower * 1000 * molPerM3;
        double hv = upper * 1000 * molPerM3;
        return new FuelProperties(lower * 1e6 / mass, upper * 1e6 / mass,
            oxygen / 0.20946 * DryAirGramsPerMol / mass, (carbon + inletCo2) * 44.0095 / mass,
            water * 18.01528 / mass, lv / Math.Sqrt(relative), hv / Math.Sqrt(relative),
            relative, lv, hv, carbon * 44.0095 / mass, mass / 1000, z, combustionK);
    }

    // Molar mass (g/mol), summation factor at 15 °C, heats (kJ/mol) and
    // coefficients (mol per mol fuel). Numerical source and checks in docs/FUEL_PROPERTIES.md.
    private static (double GramsPerMol, double Summation, double L25, double H25,
        double L15, double H15, double Oxygen, double Carbon, double Water) Data(string name) => name switch
    {
        "Methane" => (16.04246, 0.04452, 802.6, 890.58, 802.69, 891.51, 2.0, 1, 2),
        "Ethane" => (30.06904, 0.0919, 1428.64, 1560.69, 1428.84, 1562.14, 3.5, 2, 3),
        "Propane" => (44.09562, 0.1344, 2043.11, 2219.17, 2043.37, 2221.1, 5.0, 3, 4),
        "NormalButane" => (58.1222, 0.184, 2657.32, 2877.4, 2657.6, 2879.76, 6.5, 4, 5),
        "IsoButane" => (58.1222, 0.1722, 2648.12, 2868.2, 2648.42, 2870.58, 6.5, 4, 5),
        "NormalPentane" => (72.14878, 0.2361, 3271.67, 3535.77, 3272.0, 3538.6, 8.0, 5, 6),
        "IsoPentane" => (72.14878, 0.2251, 3264.73, 3528.83, 3265.08, 3531.68, 8.0, 5, 6),
        "NormalHexane" => (86.17536, 0.3001, 3886.84, 4194.95, 3887.21, 4198.24, 9.5, 6, 7),
        "NormalHeptane" => (100.20194, 0.3668, 4501.3, 4853.43, 4501.72, 4857.18, 11.0, 7, 8),
        "NormalOctane" => (114.22852, 0.4346, 5115.66, 5511.8, 5116.11, 5516.01, 12.5, 8, 9),
        "NormalNonane" => (128.2551, 0.503, 5730.99, 6171.15, 5731.49, 6175.82, 14.0, 9, 10),
        "NormalDecane" => (142.28168, 0.5991, 6345.59, 6829.77, 6346.14, 6834.9, 15.5, 10, 11),
        "Hydrogen" => (2.0159, 0.0, 241.81, 285.83, 241.72, 286.15, 0.5, 0, 1),
        "HydrogenSulfide" => (34.082, 0.1, 517.99, 562.01, 517.95, 562.38, 1.5, 0, 1),
        "CarbonMonoxide" => (28.01, 0.0224, 282.98, 282.98, 282.91, 282.91, 0.5, 1, 0),
        "Helium" => (4.0026, 0.0002, 0.0, 0.0, 0.0, 0.0, 0, 0, 0),
        "Argon" => (39.948, 0.0283, 0.0, 0.0, 0.0, 0.0, 0, 0, 0),
        "Nitrogen" => (28.0134, 0.017, 0.0, 0.0, 0.0, 0.0, 0, 0, 0),
        "Oxygen" => (31.9988, 0.0283, 0.0, 0.0, 0.0, 0.0, -1, 0, 0),
        "CarbonDioxide" => (44.0095, 0.0752, 0.0, 0.0, 0.0, 0.0, 0, 0, 0),
        _ => throw new ArgumentException($"Unsupported dry fuel component '{name}'.", nameof(name))
    };
}
