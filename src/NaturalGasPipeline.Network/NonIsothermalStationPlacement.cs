using NaturalGasPipeline.Core.Common;
using NaturalGasPipeline.Core.Flow;
using NaturalGasPipeline.Core.Numerics;
using UnitsNet;

namespace NaturalGasPipeline.Network;

/// <summary>Where the problem's mass flow is prescribed.</summary>
public enum RouteFlowBasis
{
    /// <summary>It enters at A. Fuel reduces the delivery.</summary>
    Supply,

    /// <summary>It is delivered at B. Fuel is added to the supply.</summary>
    Delivery
}

/// <summary>
/// Placement methods 1 and 2 with gas temperature and turbine fuel. Every node
/// gets the same <see cref="StationEquipment"/>.
///
/// Temperature and flow at a point depend on everything upstream, so the
/// isothermal methods' backward march from B is replaced by a search on the
/// delivery pressure of a forward march. Both give the isothermal layout when
/// the gas stays at soil temperature and no fuel is taken (see tests).
/// </summary>
public sealed class NonIsothermalStationPlacement
{
    private const int MaximumStations = 500;
    private const double PressureTolerance = 1e-3; // Pa, on the unknown pressure
    private const double PositionTolerance = 1e-3; // m

    private readonly NonIsothermalRouteSolver _solver;
    private readonly StationEquipment _equipment;

    public NonIsothermalStationPlacement(NonIsothermalRouteSolver solver, StationEquipment equipment)
    {
        Guard.NotNull(solver);
        Guard.NotNull(equipment);
        _solver = solver;
        _equipment = equipment;
    }

    /// <summary>
    /// Method 1: a station wherever the pressure falls to the minimum suction. The last one
    /// discharges only what B needs. If B would still receive too little, one more station
    /// is placed where its full discharge pressure delivers the target.
    /// </summary>
    /// <exception cref="StationPlacementInfeasibleException">The criteria cannot be met.</exception>
    public NonIsothermalRouteSolution MaximumSpacing(StationPlanningProblem problem, Temperature inletTemperature, RouteFlowBasis basis) =>
        Place(problem, inletTemperature, basis, MaximumSpacingLayout);

    /// <summary>
    /// Method 2: <paramref name="stationCount"/> stations with the same suction and discharge
    /// pressures. The common suction pressure is the one that delivers the target at B.
    /// </summary>
    /// <exception cref="StationPlacementInfeasibleException">The criteria cannot be met with that count.</exception>
    public NonIsothermalRouteSolution EqualRatio(
        StationPlanningProblem problem, Temperature inletTemperature, RouteFlowBasis basis, int stationCount)
    {
        if (stationCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(stationCount), stationCount, "At least one station is required.");
        }

        return Place(problem, inletTemperature, basis, run => EqualRatioLayout(run, stationCount));
    }

    private NonIsothermalRouteSolution Place(
        StationPlanningProblem problem, Temperature inletTemperature, RouteFlowBasis basis,
        Func<Run, IReadOnlyList<RouteStation>> layout)
    {
        Guard.NotNull(problem);
        Guard.NotNull(problem.Criteria);

        if (!Guard.IsDefined(basis))
        {
            throw new ArgumentOutOfRangeException(nameof(basis), basis, "Unknown flow basis.");
        }

        PlanningGuard.RequirePositive(inletTemperature.Kelvins, nameof(inletTemperature));

        NonIsothermalRouteSolution ForSupply(double supply) =>
            _solver.Solve(problem, inletTemperature, layout(new Run(_solver, _equipment, problem, inletTemperature, supply)), supply);

        double flow = PlanningGuard.RequirePositive(problem.MassFlow.KilogramsPerSecond, nameof(problem.MassFlow));
        return basis == RouteFlowBasis.Supply ? ForSupply(flow) : NonIsothermalRouteSolver.ForDelivery(flow, ForSupply);
    }

    private static IReadOnlyList<RouteStation> MaximumSpacingLayout(Run run)
    {
        var layout = new List<RouteStation>();
        RouteState sectionInlet = run.Inlet;
        RouteState lastSuction = run.Inlet;

        while (true)
        {
            NonIsothermalRouteSolver.SectionMarch m = run.March(sectionInlet, run.Length, run.MinimumSuction);

            if (!m.Stopped || run.Length - m.Outlet.Chainage.Meters <= 1e-6)
            {
                break;
            }

            if (layout.Count == MaximumStations)
            {
                throw new StationPlacementInfeasibleException(
                    $"More than {MaximumStations} stations would be needed: the flow is too large for this pipe and these pressures.");
            }

            lastSuction = m.Outlet;
            layout.Add(run.Station(layout.Count + 1, lastSuction, run.Discharge));
            sectionInlet = run.Compress(layout[^1], lastSuction);
        }

        double surplus = run.DeliveryPressure(sectionInlet) - run.Target;

        if (surplus >= 0.0)
        {
            if (layout.Count == 0)
            {
                return layout;
            }

            // Trim the last station to what B needs, never below its suction.
            double Surplus(double discharge) => run.DeliveryPressure(
                run.Compress(run.Station(layout.Count, lastSuction, discharge), lastSuction)) - run.Target;

            double suction = lastSuction.Pressure.Pascals;
            double trimmed = Surplus(suction) >= 0.0
                ? suction
                : BrentRootSolver.FindRoot(Surplus, suction, run.Discharge, PressureTolerance);
            layout[^1] = run.Station(layout.Count, lastSuction, trimmed);
            return layout;
        }

        // One more station at full discharge pressure, where it delivers the target.
        double Excess(double x)
        {
            RouteState suction = run.March(sectionInlet, x, stopAt: null).Outlet;
            return suction.Pressure.Pascals > run.Discharge
                ? surplus
                : run.DeliveryPressure(run.Compress(run.Station(layout.Count + 1, suction, run.Discharge), suction)) - run.Target;
        }

        double from = sectionInlet.Chainage.Meters + 1.0;
        double to = run.Length - 1.0;

        if (from >= to || Excess(from) >= 0.0 || Excess(to) <= 0.0)
        {
            throw new StationPlacementInfeasibleException(
                "Cannot deliver the target pressure: no position of one more station at its discharge pressure is enough.");
        }

        double position = BrentRootSolver.FindRoot(Excess, from, to, PositionTolerance);
        RouteState last = run.March(sectionInlet, position, stopAt: null).Outlet;
        layout.Add(run.Station(layout.Count + 1, last, run.Discharge));
        return layout;
    }

    private static IReadOnlyList<RouteStation> EqualRatioLayout(Run run, int count)
    {
        // Stations for a common suction pressure, and the delivery pressure less the target.
        // null: B is reached before the last station, so the suction pressure is too low.
        (List<RouteStation> Layout, double Surplus)? Try(double suctionPressure)
        {
            var layout = new List<RouteStation>(count);
            RouteState state = run.Inlet;

            for (int i = 1; i <= count; i++)
            {
                NonIsothermalRouteSolver.SectionMarch m = run.March(state, run.Length, suctionPressure);

                if (!m.Stopped || run.Length - m.Outlet.Chainage.Meters <= 1e-6)
                {
                    return null;
                }

                layout.Add(run.Station(i, m.Outlet, run.Discharge));
                state = run.Compress(layout[^1], m.Outlet);
            }

            return (layout, run.DeliveryPressure(state) - run.Target);
        }

        // Continuous where the last station reaches B: it would deliver its discharge pressure.
        double Surplus(double suctionPressure) => Try(suctionPressure)?.Surplus ?? run.Discharge - run.Target;

        double low = run.MinimumSuction;
        double high = run.Discharge * (1.0 - 1e-6);

        if (run.Target >= run.Discharge)
        {
            throw new StationPlacementInfeasibleException("The delivery pressure is not below the station discharge pressure.");
        }

        if (Surplus(low) < 0.0)
        {
            throw new StationPlacementInfeasibleException(
                $"{count} station(s) cannot meet the criteria: the suction pressure would have to fall below the minimum " +
                $"{low / 1e6:F3} MPa. Use more stations.");
        }

        if (Surplus(high) > 0.0)
        {
            throw new StationPlacementInfeasibleException(
                "No station is needed: a discharge pressure at A already delivers the target at B.");
        }

        double suction = BrentRootSolver.FindRoot(Surplus, low, high, PressureTolerance);
        return Try(suction)?.Layout
            ?? throw new StationPlacementInfeasibleException($"{count} station(s) are more than this route needs.");
    }

    /// <summary>One placement calculation at a fixed supply flow. Lengths in m, pressures in Pa absolute.</summary>
    private sealed class Run
    {
        private readonly NonIsothermalRouteSolver _solver;
        private readonly StationEquipment _equipment;
        private readonly RouteProfile _route;
        private readonly double _step;

        public Run(NonIsothermalRouteSolver solver, StationEquipment equipment, StationPlanningProblem problem,
            Temperature inletTemperature, double supply)
        {
            StationPlanningCriteria c = problem.Criteria;
            _solver = solver;
            _equipment = equipment;
            _route = new RouteProfile(problem.Route, problem.InternalDiameter, problem.AbsoluteRoughness);
            _step = PlanningGuard.RequirePositive(c.MaximumStepLength.Meters, nameof(c.MaximumStepLength));
            Target = PlanningGuard.RequirePositive(c.DeliveryPressure.Pascals, nameof(c.DeliveryPressure));
            Discharge = PlanningGuard.RequirePositive(c.Discharge, nameof(c.StationDischargePressure));
            MinimumSuction = PlanningGuard.RequirePositive(c.MinimumSuction, nameof(c.MinimumSuctionPressure));
            double inlet = PlanningGuard.RequirePositive(c.InletPressure.Pascals, nameof(c.InletPressure));

            if (inlet <= MinimumSuction || Discharge <= MinimumSuction)
            {
                throw new ArgumentException(
                    "The inlet and station discharge pressures must be above the minimum suction pressure.", nameof(problem));
            }

            Inlet = new RouteState(UnitsNet.Length.Zero, c.InletPressure, inletTemperature, MassFlow.FromKilogramsPerSecond(supply));
        }

        public RouteState Inlet { get; }

        public double Length => _route.Length;

        public double Target { get; }

        public double Discharge { get; }

        public double MinimumSuction { get; }

        public NonIsothermalRouteSolver.SectionMarch March(RouteState from, double end, double? stopAt) =>
            _solver.March(_route, _step, from, end, stopAt);

        public RouteStation Station(int number, RouteState suction, double discharge) =>
            new($"CS-{number}", suction.Chainage, Pressure.FromPascals(discharge), _equipment);

        public RouteState Compress(RouteStation station, RouteState suction) =>
            NonIsothermalRouteSolver.LineInlet(_solver.Operate(station, suction));

        /// <summary>Pressure at B without further stations. Zero when the flow does not arrive.</summary>
        public double DeliveryPressure(RouteState from)
        {
            try
            {
                return March(from, Length, stopAt: null).Outlet.Pressure.Pascals;
            }
            catch (FlowCapacityExceededException)
            {
                return 0.0;
            }
        }
    }
}
