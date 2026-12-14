namespace NaturalGasPipeline.Compression;

/// <summary>
/// Preliminary open, steady, simple-cycle turbine at fixed firing temperature.
/// Dry calorically perfect streams, positive load, complete lean combustion.
/// Temperatures in K, pressure in absolute Pa, Cp and specific R in J/(kg K).
/// Efficiencies and combustor pressure loss are fractions. Defaults are study
/// assumptions, not machine guarantees. See docs/BRAYTON.md.
/// </summary>
public sealed record BraytonCycle(
    double AmbientK = 288.15,
    double AmbientPa = 101325,
    double PressureRatio = 12,
    double FiringK = 1350,
    double CompressorEfficiency = 0.85,
    double TurbineEfficiency = 0.88,
    double ShaftEfficiency = 0.98,
    double CombustionEfficiency = 0.99,
    double CombustorLossFraction = 0.04,
    double AirCp = 1005,
    double ExhaustCp = 1150,
    double AirR = 287,
    double ExhaustR = 290)
{
    /// <summary>
    /// Size air and fuel flows for positive delivered shaft W. Supply dry LHV
    /// (J/kg), stoichiometric kg dry air/kg fuel, sensible fuel enthalpy
    /// (J/kg relative to 298.15 K) and added exhaust backpressure (Pa).
    /// Excludes idle, bleed, cooling flows, rich combustion and part-load maps.
    /// </summary>
    public BraytonDuty Solve(double shaftW, double lhvJPerKg, double airKgPerKg,
        double fuelSensibleJPerKg, double backPressurePa)
    {
        static void Positive(double x, string name, double max = double.MaxValue)
        {
            if (!(x > 0 && x <= max)) throw new ArgumentOutOfRangeException(name);
        }

        Positive(shaftW, nameof(shaftW));
        Positive(lhvJPerKg, nameof(lhvJPerKg));
        Positive(airKgPerKg, nameof(airKgPerKg));
        if (!double.IsFinite(fuelSensibleJPerKg)) throw new ArgumentOutOfRangeException(nameof(fuelSensibleJPerKg));
        if (!double.IsFinite(backPressurePa) || backPressurePa < 0) throw new ArgumentOutOfRangeException(nameof(backPressurePa));
        Positive(AmbientK, nameof(AmbientK));
        Positive(AmbientPa, nameof(AmbientPa));
        Positive(FiringK, nameof(FiringK));
        Positive(PressureRatio - 1, nameof(PressureRatio));
        Positive(AirR, nameof(AirR));
        Positive(ExhaustR, nameof(ExhaustR));
        Positive(AirCp - AirR, nameof(AirCp));
        Positive(ExhaustCp - ExhaustR, nameof(ExhaustCp));
        Positive(CompressorEfficiency, nameof(CompressorEfficiency), 1);
        Positive(TurbineEfficiency, nameof(TurbineEfficiency), 1);
        Positive(ShaftEfficiency, nameof(ShaftEfficiency), 1);
        Positive(CombustionEfficiency, nameof(CombustionEfficiency), 1);
        if (!(CombustorLossFraction >= 0 && CombustorLossFraction < 1))
            throw new ArgumentOutOfRangeException(nameof(CombustorLossFraction));

        const double referenceK = 298.15;
        double compressorK = AmbientK * (1 + (Math.Pow(PressureRatio, AirR / AirCp) - 1) / CompressorEfficiency);
        double firingPa = AmbientPa * PressureRatio * (1 - CombustorLossFraction);
        double exhaustPa = AmbientPa + backPressurePa;
        if (!(firingPa > exhaustPa && double.IsFinite(firingPa)))
            throw new InvalidOperationException("Insufficient turbine pressure ratio.");
        double exhaustK = FiringK * (1 - TurbineEfficiency * (1 - Math.Pow(exhaustPa / firingPa, ExhaustR / ExhaustCp)));

        // Combustor energy balance per kg of dry inlet air, including fuel in exhaust mass.
        double h3 = ExhaustCp * (FiringK - referenceK);
        double heat = h3 - AirCp * (compressorK - referenceK);
        double available = CombustionEfficiency * lhvJPerKg + fuelSensibleJPerKg - h3;
        if (!(FiringK > compressorK && heat > 0 && available > 0))
            throw new InvalidOperationException("Infeasible combustor temperature or fuel enthalpy.");
        double ratio = heat / available;
        if (!(ratio > 0 && ratio * airKgPerKg <= 1))
            throw new InvalidOperationException("Insufficient air for complete combustion.");

        double compression = AirCp * (compressorK - AmbientK);
        double expansion = (1 + ratio) * ExhaustCp * (FiringK - exhaustK);
        double net = ShaftEfficiency * expansion - compression;
        if (!(net > 0)) throw new InvalidOperationException("No positive net shaft output.");

        double air = shaftW / net;
        double fuel = air * ratio;
        double exhaust = air + fuel;
        double capacity = exhaust * ExhaustCp;
        double shaftLoss = air * expansion * (1 - ShaftEfficiency);
        double combustionLoss = fuel * lhvJPerKg * (1 - CombustionEfficiency);
        double residual = air * AirCp * (AmbientK - referenceK) + fuel * (lhvJPerKg + fuelSensibleJPerKg)
            - combustionLoss - shaftLoss - shaftW - capacity * (exhaustK - referenceK);
        if (!(fuel > 0 && exhaustK > 0 && double.IsFinite(capacity) && double.IsFinite(residual)))
            throw new InvalidOperationException("Cycle outside representable range.");
        return new BraytonDuty(fuel, air, exhaust, exhaustK, capacity, residual, compressorK,
            air * compression, air * expansion, shaftLoss, combustionLoss, shaftW / (fuel * lhvJPerKg));
    }
}

/// <summary>Steady flows (kg/s), temperatures (K), capacity rate (W/K), powers and
/// whole-cycle energy residual (W). Shaft efficiency on chemical LHV alone excludes sensible input.</summary>
public sealed record BraytonDuty(double FuelKgS, double AirKgS, double ExhaustKgS, double ExhaustK,
    double ExhaustCapacityWPerK, double EnergyResidualW, double CompressorOutletK,
    double AirCompressorW, double TurbineW, double ShaftLossW, double CombustionLossW,
    double LhvEfficiency);
