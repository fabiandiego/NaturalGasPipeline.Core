using NaturalGasPipeline.Thermodynamics;
using UnitsNet;
using static NaturalGasPipeline.Compression.FuelRecoverySettings;
using static System.Math;

namespace NaturalGasPipeline.Compression;

/// <summary>Single shaft, dry gas. Adiabatic AGA8 stages and optional specified interstage cooling.
/// All state pressures absolute Pa and temperatures K. Rotational frequency in rev/s internally.</summary>
internal sealed class CentrifugalDesign
{
    private readonly DesignRequest r;
    private readonly StageGeometry g;
    private readonly Aga8DetailModel eos;
    private readonly PhaseEquilibrium flash;
    private readonly GasMixture gas;
    private readonly double molKg;
    private readonly Dictionary<(double, double), bool> dry = new();

    public CentrifugalDesign(GasMixture gas, DesignRequest request)
    {
        r = request;
        g = r.Geometry ?? throw new ArgumentNullException(nameof(r.Geometry));
        foreach (var x in new[] { r.InletPa, r.OutletPa, r.InletK, r.MassKgS, r.PolytropicEfficiency,
            r.MechanicalEfficiency, r.MaxTipMS, r.MaxMach, r.MaxOutletK, r.MinRpm, r.MaxRpm,
            r.MinDiameterM, r.MaxDiameterM, r.FlowCoefficient, r.WorkCoefficient, r.AllowableShearPa,
            r.IntercoolK ?? 1, g.InletVelocityRatio, g.ExitVelocityRatio, g.HubEyeRatio, g.OpenFraction,
            g.SlipFactor, g.DiffuserRatio, g.CollectorVelocityRatio, g.BladeThicknessM, g.RotorDensityKgM3,
            g.DiskStressLimitPa ?? 1, r.AmbientK, r.CoolerTargetK })
            if (!(x > 0 && double.IsFinite(x))) throw new ArgumentException("Expected finite positive design data.");
        if (r.OutletPa <= r.InletPa || r.MinRpm > r.MaxRpm || r.MinDiameterM > r.MaxDiameterM ||
            r.MaxStages is < 1 or > 20 || r.FixedStages < 1 || r.FixedStages > r.MaxStages ||
            r.PolytropicEfficiency > 1 || r.MechanicalEfficiency > 1 ||
            !(r.DriverMargin >= 0 && double.IsFinite(r.DriverMargin)) ||
            g.OpenFraction > 1 || g.SlipFactor > 1 || g.HubEyeRatio >= 1 || g.DiffuserRatio <= 1 ||
            g.BladeCount < 2 || !(g.PoissonRatio > -1 && g.PoissonRatio < .5) ||
            !Enum.IsDefined(typeof(StageDistribution), r.Distribution))
            throw new ArgumentException("Check pressure rise, efficiency, geometry, margins and search bounds.");
        if (g.Losses is { } k && new[] { k.Incidence, k.Passage, k.Diffusion, k.Collector }
            .Any(x => x < 0 || !double.IsFinite(x))) throw new ArgumentException("Invalid loss coefficients.");
        if (r.Distribution == StageDistribution.EqualWork && (r.IntercoolK != null || g.Losses != null))
            throw new ArgumentException("Equal work requires a continuous uncooled path and constant efficiency.");
        this.gas = gas;
        eos = new Aga8DetailModel(gas);
        molKg = 1000 / eos.MolarMassGramsPerMole;
        flash = new PhaseEquilibrium(gas);
    }

    private static double Rho(Aga8Properties a) => a.DensityMolPerLitre * a.MolarMassGramsPerMole;

    /// <summary>Screen the local dry state at Pa absolute and K, with phase solver failures reported.</summary>
    private void CheckPhase(double p, double t)
    {
        if (!dry.TryGetValue((p,t), out bool ok)) dry[(p,t)] = ok = flash.Flash(p,t).VaporFraction >= 1 - 1e-10;
        if (!ok) throw new InvalidOperationException($"Condensation at {p / 1e6:F4} MPa(a), {t:F2} K.");
    }

    /// <summary>Integrate dh = v dP / ηp using log pressure and JT in K/kPa.
    /// RK4 with step doubling. Return discharge K and flag limited convergence.</summary>
    private double Compress(double p1, double t1, double p2, double eta)
    {
        double span = Log(p2 / p1);
        double Slope(double x, double t)
        {
            double p = p1 * Exp(x);
            var a = State(eos, t, p);
            return p / 1000 * (a.JouleThomson + 1 / (a.DensityMolPerLitre * a.Cp * eta));
        }
        double last = double.NaN;
        for (int n = 2; n <= 1024; n *= 2)
        {
            double dx = span / n, t = t1;
            for (int i = 0; i < n; i++)
            {
                double x = i * dx;
                double a = Slope(x, t), b = Slope(x + dx/2, t + dx*a/2);
                double c = Slope(x + dx/2, t + dx*b/2), d = Slope(x + dx, t + dx*c);
                t += dx * (a + 2*b + 2*c + d) / 6;
            }
            if (Abs(t - last) < 1e-7) return t;
            last = t;
        }
        throw new InvalidOperationException("Polytropic path failed to converge.");
    }

    /// <summary>For zero prewhirl, recover local static state from total enthalpy
    /// at constant entropy via dh = v dp. Absolute Pa, K and squared speed m²/s².</summary>
    private (double p, double t, Aga8Properties state) Static(Aga8Properties total, double pa, double kelvin, double speed2)
    {
        double p = pa, t = kelvin;
        for (int i = 0; i < 30; i++)
        {
            t = Solve(eos,p,total.Entropy,t,true);
            var a = State(eos,t,p);
            double diff = (a.Enthalpy - total.Enthalpy) * molKg + speed2/2;
            if (Abs(diff) < 1e-5) return (p,t,a);
            p -= Clamp(diff * Rho(a), -.25*p, .25*p);
        }
        throw new InvalidOperationException("No static state at the prescribed velocity.");
    }

    /// <summary>Endpoint Schultz comparison in J/kg. Logarithmic mean of Pv in SI.</summary>
    private double Schultz(double p, double t, double q, Aga8Properties a, Aga8Properties b)
    {
        double idealK = Solve(eos,q,a.Entropy,t,true);
        var ideal = State(eos,idealK,q);
        double pv = p / Rho(a);
        double Mean(Aga8Properties end)
        {
            double z = q / Rho(end) / pv;
            return Abs(z-1) < 1e-7 ? pv * (z+1)/2 : pv * (z-1)/Log(z);
        }
        return (ideal.Enthalpy - a.Enthalpy) * molKg * Mean(b) / Mean(ideal);
    }

    /// <summary>Search one wheel count. Positive compression only. SI station totals, W and Nm.</summary>
    public CompressorOption Evaluate(int n)
    {
        int step = 1;
        var stages = new List<StageDesign>();
        try
        {
            double p = r.InletPa, t = r.InletK, speed = 0, cooling = 0;
            double targetWork = 0;
            CheckPhase(p,t);
            if (r.Distribution == StageDistribution.EqualWork && n > 1)
            {
                var end = State(eos, Compress(p,t,r.OutletPa,r.PolytropicEfficiency), r.OutletPa);
                targetWork = (end.Enthalpy - State(eos,t,p).Enthalpy) / n;
            }
            for (; step <= n; step++)
            {
                double q = step == n ? r.OutletPa : r.InletPa * Pow(r.OutletPa/r.InletPa, (double)step/n);
                var a = State(eos,t,p);
                if (targetWork > 0 && step != n)
                {
                    double low = p, high = r.OutletPa;
                    for (int j = 0; j < 32; j++)
                    {
                        double tq = Compress(p,t,q,r.PolytropicEfficiency);
                        var b = State(eos,tq,q);
                        double residual = (b.Enthalpy - a.Enthalpy - targetWork)*molKg;
                        if (Abs(residual) < .0001) break;
                        if (residual < 0) low = q; else high = q;
                        double trial = q - residual * r.PolytropicEfficiency * Rho(b);
                        q = trial > low && trial < high ? trial : (low+high)/2;
                        if (j == 31) throw new InvalidOperationException("Equal work did not converge.");
                    }
                }
                var stage = Wheel(step, p,t,q,a, speed, stages.FirstOrDefault()?.DiameterM ?? 0);
                if (step == 1) speed = stage.TipMS / (PI * stage.DiameterM);
                stages.Add(stage);
                t = stage.OutletK;
                p = q;
                if (step < n && r.IntercoolK is double cool && cool < t)
                {
                    cooling += r.MassKgS * molKg * (State(eos,t,p).Enthalpy - State(eos,cool,p).Enthalpy);
                    t = cool;
                    CheckPhase(p,t);
                }
            }
            double shaft = stages.Sum(x => x.WorkJPerKg) * r.MassKgS / r.MechanicalEfficiency;
            double torque = shaft / (2 * PI * speed);
            double rating = shaft * (1 + r.DriverMargin);
            double shaftD = Pow(16 * torque * (1 + r.DriverMargin) / (PI * r.AllowableShearPa), 1d/3);
            if (!(shaftD > 0 && double.IsFinite(rating + shaftD + cooling)) || stages.Any(x => x.HubM <= shaftD))
                throw new InvalidOperationException("Rated torsion shaft cannot fit the eye hub.");
            return new(n, null, stages.AsReadOnly(), speed * 60, shaft, rating, torque,
                shaftD, t, stages.Sum(x => x.HeadJPerKg), cooling);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or ArithmeticException or NotSupportedException)
        {
            return new(n, $"Stage {Min(n,step)}: {e.Message}", Array.Empty<StageDesign>());
        }
    }

    /// <summary>One mean-line stage. Absolute total Pa and K. Speed in rev/s.
    /// First stage sets shaft speed. Euler work uses zero prewhirl and backward blades.</summary>
    private StageDesign Wheel(int number, double p, double t, double q, Aga8Properties a, double speed, double firstD)
    {
        double flow = r.MassKgS / Rho(a);
        double eta = r.PolytropicEfficiency;
        for (int iteration = 0; iteration < 60; iteration++)
        {
            double end = Compress(p,t,q,eta);
            if (end > r.MaxOutletK) throw new InvalidOperationException($"Discharge {end:F2} K exceeds limit.");
            var b = State(eos,end,q);
            double work = (b.Enthalpy - a.Enthalpy)*molKg;
            if (!(work > 0)) throw new InvalidOperationException("No resolvable compression work.");
            double diameter = speed == 0 ? Pow(r.WorkCoefficient * flow * flow / (r.FlowCoefficient*r.FlowCoefficient * work), .25)
                : r.Distribution == StageDistribution.CommonDiameter ? firstD : Sqrt(work/r.WorkCoefficient)/speed;
            double hz = speed == 0 ? flow / (r.FlowCoefficient * Pow(diameter,3)) : speed;
            double u = PI * diameter * hz, cu = work/u, cm = g.ExitVelocityRatio*u, c1 = g.InletVelocityRatio*u;
            double collector = g.CollectorVelocityRatio*u;
            if (!(cu < g.SlipFactor*u)) throw new InvalidOperationException("Loading incompatible with backward blades and slip.");
            double rel2 = cm*cm + Pow(u-cu,2);
            double abs2 = cm*cm + cu*cu;
            var eyeState = Static(a,p,t,c1*c1);
            double eye = Sqrt(4*r.MassKgS/(PI*Rho(eyeState.state)*c1*g.OpenFraction*(1-Pow(g.HubEyeRatio,2))));
            double hub = eye*g.HubEyeRatio;
            double meanU = PI*hz*Sqrt((eye*eye+hub*hub)/2);
            if (g.Losses is StageLosses k)
            {
                double loss = (k.Incidence*(c1*c1+meanU*meanU) + k.Passage*rel2 +
                    k.Diffusion*abs2 + k.Collector*collector*collector)/2;
                double estimate = 1-loss/work;
                if (!(estimate > 0 && estimate <= 1)) throw new InvalidOperationException("Loss budget exceeds Euler work.");
                if (Abs(estimate - eta) > 1e-8)
                {
                    eta = (estimate+eta)/2;
                    continue;
                }
            }
            double mach = u/a.SpeedOfSound;
            double relMach = Sqrt(c1*c1 + Pow(PI*hz*eye,2)) / eyeState.state.SpeedOfSound;
            if (!(hz*60 >= r.MinRpm && hz*60 <= r.MaxRpm)) throw new InvalidOperationException($"Speed {hz*60:F0} rpm outside limits.");
            if (!(diameter >= r.MinDiameterM && diameter <= r.MaxDiameterM && eye < diameter))
                throw new InvalidOperationException($"Diameter {diameter:F4} m outside limits or eye too large.");
            if (!(u <= r.MaxTipMS)) throw new InvalidOperationException($"Tip speed {u:F2} m/s exceeds limit.");
            if (!(Max(mach,relMach) <= r.MaxMach)) throw new InvalidOperationException($"Tip or eye Mach {Max(mach,relMach):F3} exceeds limit.");
            double stress = (3+g.PoissonRatio)*g.RotorDensityKgM3*u*u/8;
            if (stress > g.DiskStressLimitPa) throw new InvalidOperationException("Solid disk stress exceeds screening limit.");
            CheckPhase(q,end);
            CheckPhase(eyeState.p,eyeState.t);
            var exit = Static(b,q,end,abs2);
            CheckPhase(exit.p,exit.t);
            var diffuser = Static(b,q,end,abs2 / Pow(g.DiffuserRatio,2));
            var scroll = Static(b,q,end,collector*collector);
            double area = r.MassKgS / (Rho(scroll.state)*collector);
            double beta2 = Atan2(cm,g.SlipFactor*u-cu);
            double metalFraction = g.BladeThicknessM*g.BladeCount/(PI*diameter*Sin(beta2));
            if (!(metalFraction < 1))
                throw new InvalidOperationException("Blades close the exit passage.");
            // Deduced metal blockage and the specified minimum blockage overlap.
            // Use the tighter free area, without counting blade metal twice.
            double open = Min(g.OpenFraction, 1-metalFraction);
            double width = r.MassKgS / (PI*diameter*cm*open*Rho(exit.state));
            if (!(width > 0 && width < diameter && double.IsFinite(width+area+stress)))
                throw new InvalidOperationException("Unphysical exit width or nonfinite rotor geometry.");
            double mu = new LeeGonzalezEakinViscosityModel().Calculate(Temperature.FromKelvins(t),
                Density.FromKilogramsPerCubicMeter(Rho(a)),gas.CalculateMolarMass()).PascalSeconds;
            return new(number,p,q,t,end,flow,eta*work,work,diameter,u,mach,
                flow/(hz*Pow(diameter,3)), work/Pow(hz*diameter,2),width,eye,hub,cu,cm,
                Atan2(c1,meanU),beta2,g.DiffuserRatio*diameter,area,c1,relMach,Rho(exit.state),
                Rho(a)*u*diameter/mu,Schultz(p,t,q,a,b),stress,diffuser.p-exit.p,eta,
                a.Entropy*molKg,b.Entropy*molKg,open);
        }
        throw new InvalidOperationException("Loss iteration failed to converge.");
    }

    public IEnumerable<string> Warnings(CompressorOption choice)
    {
        if (!eos.CompositionWithinNormalRange(out var errors))
            yield return "AGA8 composition outside normal range: " + string.Join(", ",errors);
        if (r.OutletPa > Aga8DetailModel.NormalRangeMaximumPressurePascals || choice.Stages.Any(x =>
            x.InletK < Aga8DetailModel.NormalRangeMinimumTemperatureKelvins ||
            x.OutletK > Aga8DetailModel.NormalRangeMaximumTemperatureKelvins))
            yield return "AGA8 flange state outside normal range.";
        yield return "Preliminary dry gas design. PR screening at discrete states with zero interaction coefficients. Verify water, hydrates and heavy ends.";
        yield return "Check stress, lateral dynamics, surge and choke independently. No catalogue or map was used.";
    }

    /// <summary>Trace assumptions and results in SI, with shaft speed also in rpm.</summary>
    public IEnumerable<EquipmentSheet> Sheets(CompressorOption c)
    {
        yield return new("Compressor", new DesignValue[]
        {
            new("Mass flow",r.MassKgS,"kg/s","Required"), new("Local suction",r.InletPa,"Pa(a)","Required"),
            new("Local temperature",r.InletK,"K","Required"), new("Discharge",r.OutletPa,"Pa(a)","Required"),
            new("Pressure ratio",r.OutletPa/r.InletPa,"1"), new("Stages",c.StageCount,"1"),
            new("Speed",c.Rpm,"rpm"), new("Polytropic head",c.HeadJPerKg,"J/kg"),
            new("Shaft demand",c.ShaftW,"W"), new("Mechanical efficiency",r.MechanicalEfficiency,"1","Assumed"),
            new("Driver margin",r.DriverMargin,"1","Assumed"), new("Driver rating",c.RatingW,"W"),
            new("Torque",c.TorqueNm,"N·m"), new("Allowable shear",r.AllowableShearPa,"Pa","Assumed"),
            new("Rated torsion diameter",c.ShaftDiameterM,"m"), new("Discharge temperature",c.OutletK,"K"),
            new("Intercooling",c.CoolingW,"W")
        }, $"{r.Distribution}. Lowest shaft power within 0.001%, then fewest stages. Solid shaft in pure torsion at rated power.");
        foreach (var a in c.Stages)
        {
            yield return new($"Impeller {a.Number}", new DesignValue[]
            {
                new("Suction volume",a.FlowM3S,"m³/s"), new("Euler work",a.WorkJPerKg,"J/kg"),
                new("Polytropic head",a.HeadJPerKg,"J/kg"), new("Schultz head",a.SchultzHeadJPerKg,"J/kg"),
                new("Polytropic efficiency",a.Efficiency,"1",g.Losses == null ? "Assumed" : "Loss model"),
                new("Phi",a.Phi,"1"), new("Psi",a.Psi,"1"), new("Diameter",a.DiameterM,"m"),
                new("Eye",a.EyeM,"m"), new("Hub",a.HubM,"m"), new("Exit width",a.WidthM,"m"),
                new("Blades",g.BladeCount,"1","Assumed"), new("Thickness",g.BladeThicknessM,"m","Assumed"),
                new("Slip factor",g.SlipFactor,"1","Assumed"), new("Open fraction limit",g.OpenFraction,"1","Assumed"),
                new("Exit open fraction",a.ExitOpenFraction,"1"),
                new("Specific speed",2*PI*c.Rpm/60*Sqrt(a.FlowM3S)/Pow(a.HeadJPerKg,.75),"1"),
                new("Specific diameter",a.DiameterM*Pow(a.HeadJPerKg,.25)/Sqrt(a.FlowM3S),"1"),
                new("Static rise / work",1-(a.Cm2MS*a.Cm2MS+a.Cu2MS*a.Cu2MS-a.Cm1MS*a.Cm1MS)/(2*a.WorkJPerKg),"1"),
                new("Gas loss budget",a.WorkJPerKg-a.HeadJPerKg,"J/kg"),
                new("Equivalent circular collector ID",Sqrt(4*a.VoluteAreaM2/PI),"m"),
                new("Cm1",a.Cm1MS,"m/s"), new("Cm2",a.Cm2MS,"m/s"), new("Cu2",a.Cu2MS,"m/s"),
                new("Inlet angle",a.InletAngleRad,"rad"), new("Exit angle",a.OutletAngleRad,"rad"),
                new("Tip speed",a.TipMS,"m/s"), new("Tip Mach",a.Mach,"1"), new("Eye relative Mach",a.RelativeMach,"1"),
                new("Reynolds",a.Reynolds,"1"), new("Solid disk screen",a.DiskStressPa,"Pa"),
                new("Diffuser diameter",a.DiffuserM,"m"), new("Ideal pressure recovery",a.DiffuserRecoveryPa,"Pa"),
                new(a.Number == c.StageCount ? "Volute area" : "Return area",a.VoluteAreaM2,"m²")
            }, "Zero prewhirl. Angles from negative tangent. Vaneless diffuser recovery is an ideal upper estimate.");
        }
    }
}
